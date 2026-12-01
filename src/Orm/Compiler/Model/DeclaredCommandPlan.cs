using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DeclaredCommandPlan(IInvocationOperation Constructor, MethodBinding Binding, string Text,
    ImmutableArray<DeclaredCommandOperand> Operands);

internal sealed record DeclaredTemplatePart(IInvocationOperation Call, MethodBinding Binding);

internal sealed record DeclaredCommandOperand(ScalarExpressionPlan Field, ScalarValueType Type, DeclaredTemplatePart? Part)
{
    internal IEnumerable<string> ReplayRecipes() => Part is null ? Field.ReplayRecipes() :
        Field.ReplayRecipes().Append(Part.Binding.ReplayRecipeId!);
}
