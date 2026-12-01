using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadAggregate(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding) return false;
        var method = call.TargetMethod;
        if (binding.ResultRuleId is not ("aggregate.row-count" or "aggregate.stored-value" or "aggregate.boolean-value" or "aggregate.text-value") ||
            binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != $"Korda.Orm.Sql.{method.Name}") return false;
        var args = new object?[method.Parameters.Length];
        foreach (var argument in call.Arguments)
            args[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
        result = binding.ResultRuleId switch
        {
            "aggregate.row-count" when args is [RowExpressionN row] => method.Name == nameof(Sql.CountDistinct)
                ? Sql.CountDistinct(row) : Sql.CountLargeDistinct(row),
            "aggregate.boolean-value" => StructuralSetAggregate.Boolean(method.Name, args[0], call),
            "aggregate.stored-value" => StructuralSetAggregate.Scalar(method.Name, args, call),
            "aggregate.text-value" => StructuralFieldDispatch.Visit(args[0], new StructuralSetAggregate.Text(method.Name, args, call), call),
            _ => throw StructuralSetAggregate.Unknown(call)
        };
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
