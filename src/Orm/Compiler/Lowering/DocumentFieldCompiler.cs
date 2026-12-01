using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Field<TResult> DocumentFunction<TResult>(ScalarExpressionPlan expression, FunctionId function, SqlType<TResult> result)
    {
        int child = 0;
        Field<T> Argument<T>(int ordinal, SqlType<T> type)
        {
            if (expression.RawOperands.SingleOrDefault(raw => raw.ParameterOrdinal == ordinal) is { } raw)
                return new(type, Captured(raw.CaptureOrdinal, type.Descriptor), ParameterValues.Empty);
            return Leaf(expression.Operands[child++], type);
        }

        Field<TResult> Build<T>(SqlType<T> type)
        {
            var document = Argument(0, type);
            if (expression.Invocation.TargetMethod.Parameters.Length == 1)
                return Sql.JsonOperation(function, document, result);
            var key = expression.RawOperands.Any(raw => raw.ParameterOrdinal == 1) ? Argument(1, SqlTypes.Text) : Text(expression.Operands[child]);
            return Sql.JsonOperation(function, document, result, key);
        }

        var source = expression.Invocation.TargetMethod.Parameters[0].Type;
        var carrier = DocumentScalar.Field(source) ?? DocumentScalar.Find(source);
        return carrier?.Member switch
        {
            nameof(Sql.JsonType) => Build(Sql.JsonType),
            nameof(Sql.NullableJsonType) => Build(Sql.NullableJsonType),
            nameof(Sql.JsonbType) => Build(Sql.JsonbType),
            nameof(Sql.NullableJsonbType) => Build(Sql.NullableJsonbType),
            _ => throw new InvalidOperationException("The operand lost its proved document type.")
        };
    }

    private Condition DocumentTest(ScalarExpressionPlan expression)
    {
        var operand = expression.Operands[^1];
        Condition Test<T>(Field<T> field) => expression.Binding.OperationId switch
        {
            "document.is-json" => field.IsJson(),
            "document.is-not-json" => field.IsNotJson(),
            _ => Predicate(expression.Operands[0]).WithIsJsonField(field)
        };
        try
        {
            return DocumentScalar.Field(operand.Invocation.Type)?.Member switch
            {
                nameof(Sql.JsonType) => Test(Leaf(operand, Sql.JsonType)),
                nameof(Sql.NullableJsonType) => Test(Leaf(operand, Sql.NullableJsonType)),
                nameof(Sql.JsonbType) => Test(Leaf(operand, Sql.JsonbType)),
                nameof(Sql.NullableJsonbType) => Test(Leaf(operand, Sql.NullableJsonbType)),
                _ => Test(Text(operand))
            };
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }
}
