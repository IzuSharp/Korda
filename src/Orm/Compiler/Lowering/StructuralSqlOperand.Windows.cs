using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadWindow(IOperation input, out object? value)
    {
        value = null;
        var method = input switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            IPropertyReferenceOperation property => property.Property.GetMethod,
            _ => null
        };
        if (method is null || matcher.Match(method).Binding is not { } binding ||
            !(binding.ResultRuleId == "window.closed" || windowHandles is not null && binding.ResultRuleId == "window.parameter" || windowInput is not null && binding.ResultRuleId == "window.mixed") ||
            binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{method.ContainingType.Name}.{method.Name}") return false;

        if (input is IInvocationOperation call)
        {
            var receiver = call.Instance is null ? null : Read(call.Instance, call.Instance.Type!);
            var arguments = new object?[method.Parameters.Length];
            foreach (var argument in call.Arguments)
                arguments[argument.Parameter!.Ordinal] = Read(argument.Value, argument.Parameter.Type);
            value = StructuralWindowOperations.Apply(method.ContainingType.Name, method.Name, receiver, arguments, call);
        }
        else
        {
            value = method.Name switch
            {
                "get_CurrentRow" => WindowBound.CurrentRow,
                "get_UnboundedPreceding" => WindowBound.UnboundedPreceding,
                "get_UnboundedFollowing" => WindowBound.UnboundedFollowing,
                _ => throw new Unproved(input, "ORMPC004", "The frame boundary requires a known window bound.")
            };
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }
}
