using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal sealed record SelectorDecision(int EvaluationStepOrdinal, int SelectedArm);
internal sealed record ProfileCandidate(string Name, SqlProfile Profile, string Provenance, bool Opportunistic = false);
internal sealed record RejectedProfile(ProfileCandidate Candidate, string Reason);
internal sealed record RenderedPlan(TemplateId TemplateId, string Sql, SqlProfile Profile,
    ImmutableArray<ParameterOccurrence> Parameters, ImmutableArray<ListParameterShape> ListParameters,
    ResultShape? Result)
{
    internal StatementSessionRequirement SessionRequirement { get; init; }
    internal bool RequiresZeroRowsets { get; init; }
    internal int RenderRelationCount { get; init; }
    internal ImmutableArray<string> AppliedRuleIds { get; init; } = [];
    public ImmutableArray<ParameterOccurrence> Parameters { get; } = [.. Parameters];
    public ImmutableArray<ListParameterShape> ListParameters { get; } = [.. ListParameters];
}

internal sealed record VariantPlan(ImmutableArray<SelectorDecision> SelectorPath, int VariantIndex,
    SqlNode Root, ImmutableArray<int> UsedCaptureOrdinals, ImmutableDictionary<string, RenderedPlan> Templates)
{
    public ImmutableArray<SelectorDecision> SelectorPath { get; } = [.. SelectorPath];
    public ImmutableArray<int> UsedCaptureOrdinals { get; } = [.. UsedCaptureOrdinals];
}

internal sealed record ReplayBinding(int LogicalSlot, int SourceId, int? ElementIndex, int? ExpectedCount);
internal sealed record CaptureReplayPlan(string MethodIdentity, ImmutableArray<string> ReplayRecipeIds,
    ImmutableArray<ReplayBinding> FrozenCaptures, ImmutableArray<ReplayBinding> ExplicitInputs,
    ImmutableArray<ReplayBinding> ListShapes, ImmutableArray<BindingBoundaryPlan> BindingBoundaries,
    ImmutableArray<int> RetainedEvaluationSteps, ImmutableArray<int> RetainedGuardSteps, string ResultMappingId)
{
    public ImmutableArray<string> ReplayRecipeIds { get; } = [.. ReplayRecipeIds];
    public ImmutableArray<ReplayBinding> FrozenCaptures { get; } = [.. FrozenCaptures];
    public ImmutableArray<ReplayBinding> ExplicitInputs { get; } = [.. ExplicitInputs];
    public ImmutableArray<ReplayBinding> ListShapes { get; } = [.. ListShapes];
    public ImmutableArray<BindingBoundaryPlan> BindingBoundaries { get; } = [.. BindingBoundaries];
    public ImmutableArray<int> RetainedEvaluationSteps { get; } = [.. RetainedEvaluationSteps];
    public ImmutableArray<int> RetainedGuardSteps { get; } = [.. RetainedGuardSteps];
}

internal sealed record CompiledSitePlan(QuerySite Site, ImmutableArray<CaptureSlot> Captures,
    ImmutableArray<EvaluationStep> EvaluationSteps, ImmutableArray<EvaluationGroup> EvaluationGroups,
    ImmutableArray<ExplicitParameterInput> ExplicitInputs, ImmutableArray<BindingBoundaryPlan> BindingBoundaries,
    ImmutableArray<VariantPlan> Variants, string GeneratedArgumentType, ResultShape? ResultShape,
    string ResultMappingId, ImmutableArray<string> RuntimeValidations, ImmutableArray<ProfileCandidate> ProfileCandidates,
    CaptureReplayPlan? CaptureReplayPlan, string GeneratedEntrypoint)
{
    internal Korda.Orm.Compiler.Analysis.FixedCteProjection? FixedCte { get; init; }
    internal SchemaReturning? SchemaReturning { get; init; }
    internal StructuralQuery? StructuralQuery { get; init; }
    internal StructuralInputQuery? StructuralInputQuery { get; init; }
    internal StaticDdl? Ddl { get; init; }
    internal DeclaredCommandPlan? DeclaredCommand { get; init; }
    internal ClosedMutationCommand? ClosedMutationCommand { get; init; }
    internal bool IsNonQuery => SchemaCommand is not null || Ddl is not null || DeclaredCommand is not null || ClosedMutationCommand is not null || ExplicitScalar?.IsCommand == true;
    internal SchemaCommand? SchemaCommand { get; init; }
    internal ExplicitScalarBinding? ExplicitScalar { get; init; }
    internal ImmutableDictionary<TextSpan, string>? ReceiverOperations =>
        StructuralQuery?.ReceiverOperations ?? StructuralInputQuery?.ReceiverOperations ?? ClosedMutationCommand?.ReceiverOperations ??
        Ddl?.ReceiverOperations ?? ExplicitScalar?.ReceiverOperations;
    internal Korda.Orm.Compiler.Lowering.FiniteQueryPlan? FiniteQuery { get; init; }
    internal ConditionalProjection? Conditional { get; init; }
    internal DtoProjection? DtoProjection { get; init; }
    internal SchemaProjection? SchemaProjection { get; init; }
    internal ScalarExpressionPlan? ScalarExpression { get; init; }
    public ImmutableArray<CaptureSlot> Captures { get; } = [.. Captures];
    public ImmutableArray<EvaluationStep> EvaluationSteps { get; } = [.. EvaluationSteps];
    public ImmutableArray<EvaluationGroup> EvaluationGroups { get; } = [.. EvaluationGroups];
    public ImmutableArray<ExplicitParameterInput> ExplicitInputs { get; } = [.. ExplicitInputs];
    public ImmutableArray<BindingBoundaryPlan> BindingBoundaries { get; } = [.. BindingBoundaries];
    public ImmutableArray<VariantPlan> Variants { get; } = [.. Variants];
    public ImmutableArray<string> RuntimeValidations { get; } = [.. RuntimeValidations];
    public ImmutableArray<ProfileCandidate> ProfileCandidates { get; } = [.. ProfileCandidates];
}
