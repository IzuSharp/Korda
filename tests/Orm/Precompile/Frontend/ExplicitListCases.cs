using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ExplicitListCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class BoundMembership {
                public bool? Separate(SqlProfile p, Func<ListParam<int>,ParameterValues> obtain, OrmSession s) {
                    var list = Sql.ListParam("items", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().In(list))), p, RenderShape.Empty.WithList(list, 2)).Bind(obtain(list)).First(s);
                }
                public bool? Empty(SqlProfile p, ParameterValues supplied, OrmSession s) {
                    var list = Sql.ListParam("empty", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().NotIn(list))), p, RenderShape.Empty.WithList(list, 0)).Bind(supplied).First(s);
                }
                public bool? Combined(SqlProfile p, int a, int b, OrmSession s) {
                    var list = Sql.ListParam("items", SqlTypes.Int32);
                    return SqlRenderer.RenderAndBind(Sql.Select(Sql.Field(Sql.One().NotIn(list))), p, ParameterValues.Empty.WithList(list, new[] { a, b })).First(s);
                }
                public bool? Unknown(SqlProfile p, int count, ParameterValues supplied, OrmSession s) {
                    var list = Sql.ListParam("items", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().In(list))), p, RenderShape.Empty.WithList(list, count)).Bind(supplied).First(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DeclaredLists.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default)
            .Where(site => site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.Execution.QueryExecutionExtensions.First`", StringComparison.Ordinal)).ToArray();
        if (sites.Length != 4 || sites[3].Plan != null || sites[3].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("An unproved list arity entered the explicit binding path: " + string.Join(", ", sites.Select(s => $"{s.Site.Root.Syntax.SpanStart} {s.Site.TerminalSymbolId} {s.Plan != null} [{s.Diagnostic?.Code}]")));
        var edits = new List<SiteReplacement>();
        foreach (var (site, count) in sites.Take(3).Zip(new[] { 2, 0, 2 }))
        {
            if (site.Plan is not { } plan || plan.ExplicitInputs.Length != count + 1 || plan.ExplicitInputs[0].SourceKind != ExplicitInputKind.ListShape ||
                plan.CaptureReplayPlan?.ListShapes is not [{ ExpectedCount: var shape }] || shape != count || plan.Variants is not [var variant])
                throw new InvalidDataException("Missing logical list shape or explicit sources: " + site.Diagnostic);
            foreach (var template in variant.Templates.Values)
                if (template.ListParameters is not [{ Count: var size }] || size != count ||
                    !template.Parameters.Select(p => p.ElementIndex).SequenceEqual(Enumerable.Range(0, count)))
                    throw new InvalidDataException("The explicit list's shape or physical order changed.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
        VerifyRecords(basis, profiles);
    }

    private static void VerifyRecords(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution;
            class RecordMembership {
                public bool? Physical(OrmSession s) {
                    var table = Table.Define(Sql.Name("membership_records"));
                    var n = table.Column("n", SqlTypes.Int32);
                    var row = Sql.SelectDynamic(n).From(table).First(s);
                    return Sql.Select(Sql.Field(Sql.One().In((IEnumerable<DynamicRecord>)[row]))).First(s);
                }
                public bool? Direct(OrmSession s) {
                    var row = Sql.SelectDynamic(Sql.One()).First(s);
                    return Sql.Select(Sql.Field(Sql.Two().NotIn(new[] { row, row }))).First(s);
                }
                public bool? Empty(OrmSession s) => Sql.Select(Sql.Field(Sql.One().In(new DynamicRecord[0]))).First(s);
                public bool? Unproved(OrmSession s, DynamicRecord row) =>
                    Sql.Select(Sql.Field(Sql.One().NotIn((IEnumerable<DynamicRecord>)[row]))).First(s);
                public bool? WrongType(OrmSession s) {
                    var row = Sql.SelectDynamic(Sql.Literal("text")).First(s);
                    return Sql.Select(Sql.Field(Sql.One().In(new[] { row }))).First(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RecordMembership.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Require, SqlPrecompilePolicy.Auto })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default)
                .Where(s => s.Site.Root.Syntax.ToString().StartsWith("Sql.Select(Sql.Field(", StringComparison.Ordinal)).ToArray();
            if (sites.Length != 5 || sites.Skip(3).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("An opaque or mismatched materialized record was accepted.");
            var edits = new List<SiteReplacement>();
            foreach (var (site, count) in sites.Take(3).Zip(new[] { 1, 2, 0 }))
            {
                if (site.Plan is not { Variants: [var variant] } plan || plan.Captures.Length != count ||
                    variant.Templates.Count != profiles.Length || variant.Templates.Values.Any(t => t.Parameters.Length != count ||
                    !t.ListParameters.IsEmpty || t.Parameters.Any(p => p.Type != SqlTypes.Int32.Descriptor)))
                    throw new InvalidDataException("The materialized record lost its physical cell layout: " + site.Diagnostic);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
