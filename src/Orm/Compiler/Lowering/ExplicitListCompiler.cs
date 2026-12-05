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
        var shape = RenderShape.Empty;
        foreach (var handle in list.Lists)
            shape = shape.WithList(handle.Shape.Slot, handle.Shape.ElementType, handle.Shape.Count);
        var accepted = ProfileLowering.Render(profiles, SessionProfileFacts.ExactFactoryProfile(binding.Profile, model, token),
            p => SqlRenderer.Compile(list.Body, p, shape), rejected, token, knownSource: "render");
        var usedElements = accepted.SelectMany(x => x.Template.Parameters).Select(p => (p.Slot, p.ElementIndex))
            .Distinct().ToLookup(element => element.Slot, element => element.ElementIndex);

        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        int Step(EvaluationStepKind kind, IOperation operation, params int[] dependencies)
        {
            int ordinal = steps.Count;
            steps.Add(new(ordinal, kind, operation.Syntax.Span, [.. dependencies], operation.Type));
            return ordinal;
        }
        var handleSteps = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        int lastHandleStep = -1;
        foreach (var reference in list.SourceReads)
        {
            lastHandleStep = Step(EvaluationStepKind.Value, reference, lastHandleStep < 0 ? [] : [lastHandleStep]);
            handleSteps.TryAdd(reference.Local, lastHandleStep);
        }
        int query = binding.Combined ? Step(EvaluationStepKind.Value, binding.Query, lastHandleStep) : lastHandleStep;
        int profile = Step(EvaluationStepKind.Value, binding.Profile, query);
        int extent = Step(EvaluationStepKind.Value, list.ShapeSource, profile);
        int rendered = Step(EvaluationStepKind.Guard, binding.Render, extent);
        int values = binding.Combined ? extent : Step(EvaluationStepKind.Value, binding.Values, rendered);
        int bound = Step(EvaluationStepKind.Binding, binding.Bind, rendered, values);
        int previous = bound;
        foreach (var arg in terminal.Arguments.Where(a => a.Parameter!.Ordinal != 0 && a.ArgumentKind != ArgumentKind.DefaultValue))
            previous = Step(EvaluationStepKind.TerminalArgument, arg.Value, previous);
        var inputs = ImmutableArray.CreateBuilder<ExplicitParameterInput>();
        var shapeInputs = new Dictionary<SlotId, ExplicitParameterInput>();
        var elementInputs = new Dictionary<(SlotId, int), ExplicitParameterInput>();
        foreach (var handle in list.Lists)
        {
            var logical = handle.Shape;
            int logicalSlot = checked((int)logical.Slot.Value - 1);
            ExplicitParameterInput Input(ExplicitInputKind kind, int index, int? result) => new(inputs.Count, 0, kind,
                logicalSlot, handle.Carrier, logical.ElementType, handle.Reference, handle.Reference.Syntax.Span,
                handleSteps[handle.Reference.Local], binding.Values, binding.Values.Syntax.Span, values, index, logical.Count, result);
            var shapeInput = Input(ExplicitInputKind.ListShape, -1, null);
            shapeInputs.Add(logical.Slot, shapeInput);
            inputs.Add(shapeInput);
            foreach (int index in usedElements[logical.Slot].Order())
            {
                var item = Input(ExplicitInputKind.ListElement, index, elementInputs.Count);
                elementInputs.Add((logical.Slot, index), item);
                inputs.Add(item);
            }
        }
        foreach (var (candidate, t) in accepted)
        {
            if (t.Lists.Any(logical => !shapeInputs.TryGetValue(logical.Slot, out var input) ||
                input.Descriptor != logical.ElementType || input.ExpectedCount != logical.Count))
                throw new InvalidOperationException("The rendered list and its fixed element bindings disagree.");
            templates.Add(candidate.Name, new(t.Id, t.Sql, candidate.Profile, t.Parameters, t.Lists, t.Result) { AppliedRuleIds = t.AppliedRules });
            var occurrences = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
            foreach (var parameter in t.Parameters)
            {
                var input = elementInputs[(parameter.Slot, parameter.ElementIndex)];
                occurrences.Add(new(parameter.Ordinal, input.LogicalSlot, input.ElementIndex, TokenSourceKind.ExplicitParameterInput,
                    input.InputId, input.ResultTokenOrdinal!.Value));
            }
            layouts.Add(new(0, candidate.Name), new(t.Id, [.. t.Lists.Select(l => shapeInputs[l.Slot].InputId)], occurrences.ToImmutable()));
        }
        var boundary = new BindingBoundaryPlan(0, binding.Combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind,
            RuntimeValuePlanner.Describe(binding.Bind, binding.BindMethod, model, token), binding.Bind.Syntax.Span,
            binding.Combined ? [query, profile, values] : [rendered, values], bound, profile, values, [.. inputs.Select(i => i.InputId)],
            layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, templates.Values.Any(t => t.Parameters.IsEmpty));
        string row = ClrIdentityBuilder.FromSymbol(terminal.TargetMethod.TypeArguments.Single(), model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, binding.Recipes, [],
            [.. inputs.Where(i => i.SourceKind == ExplicitInputKind.ListElement).Select(i => new ReplayBinding(i.LogicalSlot, i.InputId, i.ElementIndex, i.ExpectedCount))],
            [.. inputs.Where(i => i.SourceKind == ExplicitInputKind.ListShape).Select(i => new ReplayBinding(i.LogicalSlot, i.InputId, null, i.ExpectedCount))], [boundary], [.. steps.Select(s => s.Ordinal)], [rendered], row);
        return new(site, [], steps.ToImmutable(), [], inputs.ToImmutable(), [boundary],
            [new([], 0, list.Body.Node, [], templates.ToImmutable())], "Args_" + site.SiteId, list.Body.Projection.Shape, row, [],
            [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId) { ExplicitScalar = binding };
    }
}
