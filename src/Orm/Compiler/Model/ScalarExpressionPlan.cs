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
    internal SqlDatePart? DatePart { get; init; }

    internal PostgresDeclarationRecipe? Declaration { get; init; }
    internal PostgresDeclarationRecipe? RangePredicate { get; init; }
    internal PostgresDeclarationRecipe? ProjectionDeclaration => IsQuery ? Operands[0].ProjectionDeclaration : Declaration;
    internal bool IsQuery => Binding.OperationId is "select.projection" or "select.distinct-projection" or "select.where";

    internal void RequireDeclarations(SqlProfile profile)
    {
        Declaration?.RequireProfile(profile);
        if (RangePredicate is not null)
        {
            var row = profile.Rules?.DescribeCapabilities(profile).Require(Binding.OperationId!, Binding.AvailabilityId!);
            if (row?.State is not (SqlCapabilityState.Native or SqlCapabilityState.Emulated))
                throw new KordaOrmException("KORM-DIALECT-001", Binding.OperationId!, "The profile cannot use PostgreSQL range membership.") { Profile = profile };
        }
        foreach (var operand in Operands) operand.RequireDeclarations(profile);
    }

    internal IEnumerable<string> ReplayRecipes()
    {
        foreach (var operand in Operands)
            foreach (var recipe in operand.ReplayRecipes())
                yield return recipe;
        yield return Binding.ReplayRecipeId!;
    }
}
