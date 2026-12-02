using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class ClosedQueryCompiler
{
    internal static CompiledSitePlan Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        ScalarTerminal result, IStatementPart query, ImmutableArray<string> recipes, Microsoft.CodeAnalysis.Text.TextSpan region,
        ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected, CancellationToken token)
    {
        var accepted = ProfileLowering.Render(profiles, SessionProfileFacts.ExactProfile(terminal, model, token),
            p =>
            {
                using var allocations = RelationId.AllocationScope.CountAllocations();
                var template = SqlRenderer.Compile(query, p, null);
                return (template, allocations.Used);
            }, rejected, token);
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        foreach (var (candidate, (t, relations)) in accepted)
        {
            if (!t.Parameters.IsEmpty || !t.Lists.IsEmpty)
                throw new ProfileLoweringException("ORMPC004", "A closed query cannot contain unproved parameter captures.");
            templates.Add(candidate.Name, new(t.Id, t.Sql, candidate.Profile, t.Parameters, t.Lists, t.Result) { AppliedRuleIds = t.AppliedRules, RenderRelationCount = relations });
            layouts.Add(new(0, candidate.Name), new(t.Id, [], []));
        }
        var steps = ImmutableArray.CreateBuilder<EvaluationStep>();
        foreach (var argument in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue && a.Parameter!.Ordinal != 0))
            steps.Add(new(steps.Count, EvaluationStepKind.TerminalArgument, argument.Value.Syntax.Span, steps.Count == 0 ? [] : [steps.Count - 1], argument.Value.Type));
        var inputs = steps.Select(s => s.Ordinal).ToImmutableArray();
        int bind = steps.Count;
        steps.Add(new(bind, EvaluationStepKind.Binding, terminal.Syntax.Span, inputs, null));
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind,
            RuntimeValuePlanner.Describe(terminal, endpoint, model, token), terminal.Syntax.Span, inputs, bind, null, -1, [],
            layouts.ToImmutable(), 0, region, site.SiteId, OwnershipProof.SingleUseRegion, false);
        var row = ClrIdentityBuilder.FromSymbol(result.RowType, model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, recipes, [], [], [], [boundary], [.. inputs, bind], [], row);
        return new(site, [], steps.ToImmutable(), [], [], [boundary], [new([], 0, query.StatementNode, [], templates.ToImmutable())], "Args_" + site.SiteId,
            query.DeclaredResult!, row, [], [.. accepted.Select(p => p.Candidate)], replay, "Entry_" + site.SiteId);
    }
}
