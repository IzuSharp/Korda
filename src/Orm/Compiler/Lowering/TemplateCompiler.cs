using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class TemplateCompiler
{
    internal static CompiledSitePlan CompileScalarOne(SemanticModel model, QuerySite site, IInvocationOperation terminal,
        MethodBinding endpoint, ImmutableArray<string> recipes, ImmutableArray<ProfileCandidate> profiles, CancellationToken token)
    {
        // This fixed scalar has no application-defined type, initializer or runtime value.
        // Construct the identical semantic root and use the same renderer as the Fluent API.
        var query = Sql.Select(Sql.One());
        var templates = ImmutableDictionary.CreateBuilder<string, RenderedPlan>(StringComparer.Ordinal);
        var layouts = ImmutableDictionary.CreateBuilder<VariantProfile, BoundaryLayout>();
        foreach (var profile in profiles)
        {
            token.ThrowIfCancellationRequested();
            var template = SqlRenderer.Render(query, profile.Profile);
            templates.Add(profile.Name, new(template.Id, template.Sql, template.Profile,
                template.Parameters, template.ListParameters, template.Result));
            layouts.Add(new(0, profile.Name), new([], []));
        }

        var session = terminal.Arguments.Single(a => a.Parameter?.Ordinal == 1);
        var evaluation = new EvaluationStep(0, EvaluationStepKind.TerminalArgument,
            RuntimeValuePlanner.SourceExpression(session).Span, [], session.Parameter!.Type);
        var bind = new EvaluationStep(1, EvaluationStepKind.Binding, terminal.Syntax.Span, [0], null);
        var operation = RuntimeValuePlanner.Describe(terminal, endpoint, model, token);
        var boundary = new BindingBoundaryPlan(0, BindingBoundaryKind.TerminalInternalBind, operation, terminal.Syntax.Span,
            [0], 1, null, -1, [], layouts.ToImmutable(), 0, site.SourceSpan, site.SiteId, OwnershipProof.SingleUseRegion, false);
        string mapping = ClrIdentityBuilder.FromSymbol(site.ResultSymbol, model.Compilation).CanonicalName;
        var replay = new CaptureReplayPlan(site.TerminalSymbolId, recipes, [], [], [], [boundary], [0, 1], [], mapping);
        return new(site, [], [evaluation, bind], [], [], [boundary],
            [new([], 0, query.Node, [], templates.ToImmutable())], "Args_" + site.SiteId,
            query.Projection.Shape, mapping, [], profiles, replay, "Entry_" + site.SiteId);
    }
}
