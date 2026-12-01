using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

// Operands follow parameter order. The evaluation groups retain source order independently.
internal sealed record ScalarExpressionPlan(MethodBinding Binding, IInvocationOperation Invocation,
    object? ConstantValue, int? CaptureOrdinal, ImmutableArray<ScalarExpressionPlan> Operands, int? RawOperandCaptureOrdinal)
{
    internal IEnumerable<string> ReplayRecipes()
    {
        foreach (var operand in Operands)
            foreach (var recipe in operand.ReplayRecipes())
                yield return recipe;
        yield return Binding.ReplayRecipeId!;
    }
}
