using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private sealed record DocumentReturning<TResult>(SqlType<TResult> Target) : IFieldReader<Field<TResult>>
    {
        public Field<TResult> Read<T>(Field<T> source) => source.Returning(Target);
    }

    private Field<T> ApplyDocumentOption<T>(ScalarExpressionPlan expression, SqlType<T> target, DocumentOption option)
    {
        var source = expression.Operands[0];
        try
        {
            if (DocumentOption.DefaultStep(expression.Invocation.TargetMethod))
            {
                JsonValueDefaultStep<T> step;
                try
                {
                    var document = (Field<T>)ProjectedField(source.Operands[0], option.Source, null);
                    var fallback = (Field<T>)ProjectedField(source.Operands[1], option.Source, null);
                    step = document.Default(fallback);
                }
                catch (KordaOrmException error) { throw new ScalarValidationException(source.Invocation, error); }
                return expression.Invocation.TargetMethod.Name == nameof(JsonValueDefaultStep<T>.OnEmpty) ? step.OnEmpty() : step.OnError();
            }
            if (option.TargetMember is not null)
                return VisitField(source, option.Source, new DocumentReturning<T>(target));
            var original = (Field<T>)ProjectedField(source, option.Source, null);
            Field<T> Default() => (Field<T>)ProjectedField(expression.Operands[1], option.Source, null);
            return expression.Binding.OperationId switch
            {
                "document.null-on-empty" => original.NullOnEmpty(),
                "document.error-on-empty" => original.ErrorOnEmpty(),
                "document.default-on-empty" => original.DefaultOnEmpty(Default()),
                "document.null-on-error" => original.NullOnError(),
                "document.error-on-error" => original.ErrorOnError(),
                "document.default-on-error" => original.DefaultOnError(Default()),
                _ => throw new InvalidOperationException("Unknown SQL/JSON outcome.")
            };
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }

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
