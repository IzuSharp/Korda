using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class ExplicitListCompiler
{
    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        ExplicitScalarBinding binding, BoundMembership list, ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected,
        CancellationToken token)
    {
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var shape = RenderShape.Empty.WithList(new SlotId(1), list.Descriptor, list.Count);
        var accepted = ProfileLowering.Render(profiles, SessionProfileFacts.ExactFactoryProfile(binding.Profile, model, token),
            p => SqlRenderer.Compile(list.Body, p, shape), rejected, token, knownSource: "render");
        foreach (var (candidate, t) in accepted)
        {
            if (t.Lists is not [var logical] || logical.Slot.Value != 1 || logical.ElementType != list.Descriptor || logical.Count != list.Count ||
                t.Parameters.Any(p => p.Slot != logical.Slot || p.Type != logical.ElementType || (uint)p.ElementIndex >= (uint)list.Count))
                throw new InvalidOperationException("The rendered list and its fixed element bindings disagree.");
            templates.Add(candidate.Name, new(t.Id, t.Sql, candidate.Profile, t.Parameters, t.Lists, t.Result) { AppliedRuleIds = t.AppliedRules });
            layouts.Add(new(0, candidate.Name), new(t.Id, [0], [.. t.Parameters.Select(p => new OccurrenceTokenBinding(p.Ordinal, 0, p.ElementIndex,
                TokenSourceKind.ExplicitParameterInput, p.ElementIndex + 1, p.ElementIndex))]));
        }

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        int Step(EvaluationStepKind kind, IOperation operation, params int[] dependencies)
        {
            int ordinal = steps.Count;
            steps.Add(new(ordinal, kind, operation.Syntax.Span, [.. dependencies], operation.Type));
            return ordinal;
        }
        var handle = binding.Handles.Single();
        int handleStep = Step(EvaluationStepKind.Value, handle);
        int profile = Step(EvaluationStepKind.Value, binding.Profile, handleStep);
        int extent = Step(EvaluationStepKind.Value, list.ShapeSource, profile);
        int rendered = Step(EvaluationStepKind.Guard, binding.Render, extent);
        int values = binding.Combined ? extent : Step(EvaluationStepKind.Value, binding.Values, rendered);
        int bound = Step(EvaluationStepKind.Binding, binding.Bind, rendered, values);
        int previous = bound;
        foreach (var arg in terminal.Arguments.Where(a => a.Parameter!.Ordinal != 0 && a.ArgumentKind != ArgumentKind.DefaultValue))
            previous = Step(EvaluationStepKind.TerminalArgument, arg.Value, previous);
        var inputs = ImmutableArray.CreateBuilder<ExplicitParameterInput>();
        inputs.Add(Input(ExplicitInputKind.ListShape, -1, null));
        for (int i = 0; i < list.Count; i++) inputs.Add(Input(ExplicitInputKind.ListElement, i, i));
        ExplicitParameterInput Input(ExplicitInputKind kind, int index, int? result) => new(inputs.Count, 0, kind, 0, list.Carrier,
            list.Descriptor, handle, handle.Syntax.Span, handleStep, binding.Values, binding.Values.Syntax.Span, values, index, list.Count, result);
        var boundary = new BindingBoundaryPlan(0, binding.Combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(binding.Bind, binding.BindMethod, model, token), binding.Bind.Syntax.Span, [rendered, values],
            bound, profile, values, [.. inputs.Select(i => i.InputId)], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        string row = ClrIdentityBuilder.FromSymbol(terminal.TargetMethod.TypeArguments.Single(), model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, binding.Recipes, [],
            [.. inputs.Where(i => i.SourceKind == ExplicitInputKind.ListElement).Select(i => new ReplayBinding(0, i.InputId, i.ElementIndex, list.Count))],
            [new(0, 0, null, list.Count)], [boundary], [.. steps.Select(s => s.Ordinal)], [rendered], row);
        return new(site, [], steps.ToImmutable(), [], inputs.ToImmutable(), [boundary],
            [new([], 0, list.Body.Node, [], templates.ToImmutable())], "Args_" + site.SiteId, list.Body.Projection.Shape, row, [],
            [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId) { ExplicitScalar = binding };
    }
}
