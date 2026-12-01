using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Field<int?> DocumentLength(ScalarExpressionPlan expression)
    {
        var operand = expression.Operands.Single();
        return DocumentScalar.Field(operand.Invocation.Type)?.Member switch
        {
            nameof(Sql.JsonType) => Sql.JsonArrayLength(Leaf(operand, Sql.JsonType)),
            nameof(Sql.NullableJsonType) => Sql.JsonArrayLength(Leaf(operand, Sql.NullableJsonType)),
            nameof(Sql.JsonbType) => Sql.JsonbArrayLength(Leaf(operand, Sql.JsonbType)),
            nameof(Sql.NullableJsonbType) => Sql.JsonbArrayLength(Leaf(operand, Sql.NullableJsonbType)),
            _ => throw new InvalidOperationException("A JSON length operand lost its proved document type.")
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
