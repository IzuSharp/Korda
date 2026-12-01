using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class ExplicitScalarCompiler
{
    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        ExplicitScalarBinding source, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var row = terminal.Type!;
        var identity = ClrIdentityBuilder.FromSymbol(row, model.Compilation);
        var runtimeType = SqlTypes.Int32.Descriptor;
        var descriptor = SqlTypeDescriptor.FromMetadata(runtimeType.Id, identity, runtimeType.Nullability, runtimeType.Facets);
        // One proved source handle cannot conflict with a second diagnostic name. The
        // runtime still evaluates and validates its real name at the original declaration.
        var handle = new Param<int>(new SlotId(1), "explicit", SqlTypes.Int32);
        var field = Sql.Value(handle);
        var query = Sql.Select(source.Handles.Length == 2 ? Sql.BitXor(field, field) : field);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var known = SessionProfileFacts.ExactFactoryProfile(source.Profile, model, token);
        foreach (var (profile, template) in ProfileLowering.Render(profiles, known, p => SqlRenderer.Render(query, p), rejected, token, knownSource: "render"))
        {
            if (template.Parameters.IsEmpty || template.Parameters.Any(p => p.Slot != handle.Id || p.Type != descriptor || p.ElementIndex != -1))
                throw new InvalidOperationException("Unexpected explicit scalar occurrence.");
            templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile, template.Parameters,
                template.ListParameters, template.Result) { AppliedRuleIds = template.AppliedRuleIds });
            layouts.Add(new(0, profile.Name), new([], [.. template.Parameters.Select(p =>
                new OccurrenceTokenBinding(p.Ordinal, 0, -1, TokenSourceKind.ExplicitParameterInput, 0, 0))]));
        }

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        int Step(EvaluationStepKind kind, IOperation operation, params int[] dependencies)
        {
            int index = steps.Count;
            steps.Add(new(index, kind, operation.Syntax.Span, [.. dependencies], operation.Type));
            return index;
        }
        var handleSteps = source.Handles.Select(h => Step(EvaluationStepKind.Value, h)).ToArray();
        int profileStep = Step(EvaluationStepKind.Value, source.Profile);
        int renderStep = Step(EvaluationStepKind.Guard, source.Render, [.. handleSteps, profileStep]);
        int valuesStep = Step(EvaluationStepKind.Value, source.Values, renderStep);
        int bindStep = Step(EvaluationStepKind.Binding, source.Bind, renderStep, valuesStep);
        Step(EvaluationStepKind.TerminalArgument, terminal.Arguments[1].Value, bindStep);
        var input = new ExplicitParameterInput(0, 0, ExplicitInputKind.Scalar, 0, row, descriptor, source.Handles[0],
            source.Handles[0].Syntax.Span, handleSteps[0], source.Values, source.Values.Syntax.Span, valuesStep, -1, null, 0);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(source.Bind, source.BindMethod, model, token), source.Bind.Syntax.Span,
            [renderStep, valuesStep], bindStep, profileStep, valuesStep, [0], layouts.ToImmutable(), 0, site.SourceSpan,
            site.SiteId, OwnershipProof.SingleUseRegion, false);
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, source.Recipes, [], [new(0, 0, null, null)], [],
            [boundary], [.. steps.Select(step => step.Ordinal)], [renderStep], identity.CanonicalName);
        return new(site, [], steps.ToImmutable(), [], [input], [boundary], [new([], 0, query.Node, [], templates.ToImmutable())],
            "Args_" + site.SiteId, query.Projection.Shape, identity.CanonicalName, [], [.. profiles.Where(p => templates.ContainsKey(p.Name))], replay, "Entry_" + site.SiteId)
            { ExplicitScalar = source };
    }
}
