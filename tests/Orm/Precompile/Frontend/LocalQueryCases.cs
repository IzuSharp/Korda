using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class LocalQueryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System;
            using System.Threading.Tasks;
            class Test
            {
                static void Observe(Query<int> q) {}
                static void Change(ref Query<int> q) {}
                static void Business() {}
                static int Read(int n) => n;
                int Local(int n, Func<OrmSession> open) {
                    var @event = Sql.Select(field: Sql.Value(Read(n)));
                    Business(); n++;
                    return QueryExecutionExtensions.First(session: open(), query: @event);
                }
                long Filtered(int n, OrmSession s) {
                    Query<long> q = Sql.Select(Sql.Two().Add(n)).Where(Sql.True());
                    Business(); return q.Single(s);
                }
                int Alias(OrmSession s) { var q = Sql.Select(Sql.One()); Observe(q); return q.First(s); }
                int Assign(OrmSession s) { var q = Sql.Select(Sql.One()); q = Sql.Select(Sql.Two()); return q.First(s); }
                int Address(OrmSession s) { var q = Sql.Select(Sql.One()); Change(ref q); return q.First(s); }
                int Name(OrmSession s) { var q = Sql.Select(Sql.One()); var name = nameof(q); return q.First(s); }
                int Capture(OrmSession s) { var q = Sql.Select(Sql.One()); Func<Query<int>> capture = () => q; return q.First(s); }
                int Guard(bool b, OrmSession s) { var q = Sql.Select(Sql.One()); if(b) Business(); return q.First(s); }
                int Loop(bool b, OrmSession s) { var q = Sql.Select(Sql.One()); while(b) Business(); return q.First(s); }
                int Catch(OrmSession s) { var q = Sql.Select(Sql.One()); try { Business(); } finally {} return q.First(s); }
                int Jump(OrmSession s) { var q = Sql.Select(Sql.One()); goto end; end: return q.First(s); }
                int Duplicate(OrmSession s) { var q = Sql.Select(Sql.One()); int a = q.First(s); return q.First(s); }
                int Cycle(bool again, OrmSession s) {
                    int result;
                    restart: Business(); var q = Sql.Select(Sql.One()); result = q.First(s);
                    if (again) goto restart; return result;
                }
                int Overlap(OrmSession s) { var q = Sql.Select(Sql.One()); int a = Sql.Select(Sql.One()).First(s); return q.First(s); }
                async Task<int> AwaitTerminal(int n, OrmSession s) {
                    var q = Sql.Select(Sql.Value(n)); n++; return await (q.SingleAsync(s));
                }
                async Task<int> AwaitGap(OrmSession s) {
                    var q = Sql.Select(Sql.One()); await Task.Yield(); return await q.SingleAsync(s);
                }
                async Task<int> AwaitArgument(Task<OrmSession> open) {
                    var q = Sql.Select(Sql.One()); return await q.SingleAsync(await open);
                }
                int GuardRead(OrmSession s) {
                    var q = Sql.Select(Sql.One()); if (q.First(s) == 1) return 4; return 5;
                }
                int ConditionalRead(OrmSession s, bool test) {
                    var q = Sql.Select(Sql.One()); if (test && q.First(s) == 1) return 4; return 5;
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Local.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new Exception(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 21) throw new Exception("Query-local terminal discovery changed.");
        foreach (var profile in profiles)
        {
            ScalarExpressionCases.Compare(sites[0].Plan ?? throw new Exception(sites[0].Diagnostic?.Message), profile, Sql.Select(Sql.Value(7)));
            ScalarExpressionCases.Compare(sites[1].Plan ?? throw new Exception(sites[1].Diagnostic?.Message), profile,
                Sql.Select(Sql.Two().Add(7)).Where(Sql.True()));
        }
        foreach (var site in sites.Take(2))
        {
            var plan = site.Plan!;
            var region = site.Site.QueryLocal ?? throw new Exception("Missing local ownership proof.");
            if (plan.BindingBoundaries.Single().RegionSpan != region.Span || !region.Span.Contains(region.Initializer.Syntax.Span) ||
                !region.Span.Contains(site.Site.SourceSpan) || plan.EvaluationSteps.First().SourceSpan.Start >= region.Use.SpanStart ||
                plan.EvaluationSteps[^2].Kind != EvaluationStepKind.TerminalArgument)
                throw new Exception("A local capture moved past the original definition.");
        }
        if (sites.Skip(2).Take(12).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC003") ||
            sites.Skip(14).Take(2).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC020"))
            throw new Exception("An escaping, branching or overlapping query-local region received an executable plan.");
        var awaited = sites[16].Plan ?? throw new Exception("An immediate awaited query local was rejected: " + sites[16].Diagnostic?.Code);
        foreach (var profile in profiles) ScalarExpressionCases.Compare(awaited, profile, Sql.Select(Sql.Value(7)));
        if (awaited.Site.QueryLocal is null || sites.Skip(17).Take(2).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC003"))
            throw new Exception("A local query was moved across another await.");
        var guarded = sites[19].Plan ?? throw new Exception("An unconditional query in an if predicate lost its plan.");
        foreach (var profile in profiles) ScalarExpressionCases.Compare(guarded, profile, Sql.Select(Sql.One()));
        if (guarded.Site.QueryLocal is null || sites[20].Plan is not null || sites[20].Diagnostic?.Code != "ORMPC003")
            throw new Exception("A conditional query crossed the left operand of a short-circuit test.");
    }
}
