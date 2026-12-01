using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record ConditionalProjection(IConditionalOperation Source, ScalarExpressionPlan WhenTrue,
    ScalarExpressionPlan WhenFalse, int SelectorStep);

internal sealed record RawOperandCapture(int ParameterOrdinal, int CaptureOrdinal);

// Operands follow parameter order. The evaluation groups retain source order independently.
internal sealed record ScalarExpressionPlan(MethodBinding Binding, IInvocationOperation Invocation,
    object? ConstantValue, int? CaptureOrdinal, ImmutableArray<ScalarExpressionPlan> Operands, ImmutableArray<RawOperandCapture> RawOperands)
{
    internal ImmutableArray<MethodBinding> ConstantBindings { get; init; } = [];
    internal bool IsQuery => Binding.OperationId is "select.projection" or "select.distinct-projection" or "select.where";

    internal IEnumerable<string> ReplayRecipes()
    {
        foreach (var operand in Operands)
            foreach (var recipe in operand.ReplayRecipes())
                yield return recipe;
        foreach (var constant in ConstantBindings) yield return constant.ReplayRecipeId!;
        yield return Binding.ReplayRecipeId!;
    }
}
