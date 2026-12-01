using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralInputQueryCompiler
{
    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, StructuralInputQuery source, KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles,
        ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
        {
            if (argument.Parameter!.Ordinal == 0) planner.FreezeStructuralInputs(source);
            else planner.TerminalArgument(argument);
        }
        var slots = planner.Captures.ToImmutable();
        if (slots.Length != source.Slots.Length) throw new InvalidOperationException("The structural operand capture count is inconsistent.");
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        var accepted = ProfileLowering.Render(profiles, SessionProfileFacts.ExactProfile(terminal, model, token), p =>
        {
            using var renderRelations = RelationId.AllocationScope.CountAllocations();
            var template = SqlRenderer.Compile(source.Query, p, null);
            return (template, renderRelations.Used);
        }, rejected, token);

        foreach (var (candidate, (template, relationCount)) in accepted)
        {
            var mappings = ImmutableArray.CreateBuilder<OccurrenceTokenBinding>();
            foreach (var occurrence in template.Parameters)
            {
                long index = occurrence.Slot.Value - 1;
                if (index < 0 || index >= slots.Length || occurrence.ElementIndex != -1 || slots[(int)index].Descriptor != occurrence.Type)
                    throw new InvalidOperationException("The structural SQL template refers to an unknown scalar origin.");
                var capture = slots[(int)index];
                mappings.Add(new(occurrence.Ordinal, capture.Ordinal, -1, TokenSourceKind.CaptureSlot, capture.Ordinal, capture.ResultOrdinal));
            }
            layouts.Add(new(0, candidate.Name), new([], mappings.ToImmutable()));
            templates.Add(candidate.Name, new(template.Id, template.Sql, candidate.Profile, template.Parameters, template.Lists, template.Result)
                { AppliedRuleIds = template.AppliedRules, RenderRelationCount = relationCount });
        }

        var steps = planner.Steps;
        var dependencies = Enumerable.Range(0, steps.Count).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, dependencies, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind,
            RuntimeValuePlanner.Describe(terminal, endpoint, model, token), terminal.Syntax.Span, dependencies, bind, null, -1, [],
            layouts.ToImmutable(), 0, source.Root.Syntax.Span, site.SiteId, OwnershipProof.SingleUseRegion, false);
        string row = ClrIdentityBuilder.FromSymbol(result.RowType, model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, source.Recipes,
            [.. slots.Select(s => new ReplayBinding(s.Ordinal, s.Ordinal, null, null))], [], [], [boundary], [.. dependencies, bind], [], row);
        var used = layouts.Values.SelectMany(l => l.OccurrenceTokenMap).Select(mapping => mapping.SourceId).Distinct().Order();
        return new(site, slots, steps.ToImmutable(), planner.Groups, [], [boundary],
            [new([], 0, source.Query.Node, [.. used], templates.ToImmutable())], "Args_" + site.SiteId,
            source.Query.Projection.Shape, row, [], [.. accepted.Select(item => item.Candidate)], replay, "Entry_" + site.SiteId)
            { StructuralInputQuery = source };
    }
}
