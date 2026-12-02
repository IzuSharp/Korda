using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class ScalarFieldCompiler
{
    private Field<T> Aggregate<T>(ScalarExpressionPlan expression, AggregateId id, SqlType<T> result)
    {
        var arguments = expression.Operands.Select(operand =>
        {
            var type = (INamedTypeSymbol)operand.Invocation.Type!;
            return For(ScalarValueType.Find(type.TypeArguments[0])!).Field(operand);
        }).ToArray();
        string? operation = expression.Binding.OperationId;
        try
        {
            return AggregateFieldRecipes.Build(expression.Invocation.TargetMethod, operation, id, result, arguments);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-TYPE-001")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }
}
