using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DeclaredCommandPlan(IInvocationOperation Constructor, MethodBinding Binding, string Text,
    ImmutableArray<DeclaredCommandOperand> Operands)
{
    internal CommandFragmentSource? Fragment { get; init; }

    internal ImmutableArray<string> ReplayRecipes()
    {
        var children = Operands.SelectMany(o => o.ReplayRecipes());
        if (Fragment is not null) children = children.Append(Fragment.Binding.ReplayRecipeId!);
        return [.. children, Binding.ReplayRecipeId!];
    }
}

internal sealed record CommandFragmentSource(IInvocationOperation Call, MethodBinding Binding, bool AllowAllRows);

internal sealed record DeclaredTemplatePart(IInvocationOperation Call, MethodBinding Binding);

internal sealed record DeclaredCommandOperand(ScalarExpressionPlan Expression, ScalarValueType? FieldType, DeclaredTemplatePart? Part)
{
    internal IEnumerable<string> ReplayRecipes() => Part is null ? Expression.ReplayRecipes() :
        Expression.ReplayRecipes().Append(Part.Binding.ReplayRecipeId!);
}
