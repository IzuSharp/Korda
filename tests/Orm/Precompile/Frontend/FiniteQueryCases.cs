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

internal static class FiniteQueryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class Choices {
                static int Either(OrmSession s, Func<bool> choose, Func<int> a, Func<int> b) {
                    Query<int> query; if (choose()) query = Sql.Select(Sql.Value(a())); else query = Sql.Select(Sql.Value(b()));
                    return query.Single(s);
                }
                static int Several(OrmSession s, Func<int> which, Func<int> a, Func<int> b) {
                    Query<int> query; switch(which()) { case 0: query=Sql.Select(Sql.One()); break; case 4: query=Sql.Select(Sql.Value(a())); break;
                    default: query=Sql.Select(Sql.Value(b())); break; } return query.Single(s);
                }
                static int Sequential(OrmSession s, Func<bool> first, Func<bool> second, Func<int> a, Func<int> b, Func<int> c) {
                    var query=Sql.Select(Sql.Value(a())); if(first()) query=Sql.Select(Sql.Value(b())); if(second()) query=Sql.Select(Sql.Value(c()));
                    return query.Single(s);
                }
                static int Escaped(OrmSession s, bool cond, Action<Query<int>> use) {
                    var query=Sql.Select(Sql.One()); if(cond) query=Sql.Select(Sql.Two()); use(query); return query.Single(s);
                }
            }
            """;
        var (compilation, sites) = Analyze(source, 32);
        if (sites is not [{ Plan: { FiniteQuery: { }, Variants.Length: 2 } either }, { Plan.Variants.Length: 3 },
            { Plan: { Variants.Length: 4 } seq }, { Diagnostic.Code: "ORMPC003" }])
            throw new InvalidOperationException("Finite branch classification: " + string.Join(" | ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
        foreach (var profile in profiles)
        {
            if (either.Variants.Select(v => v.Templates[profile.Name].TemplateId).Distinct().Count() != 1 ||
                either.Variants.Select(v => v.UsedCaptureOrdinals.Single()).Distinct().Count() != 2 ||
                !seq.Variants.Select(v => v.UsedCaptureOrdinals.Single()).SequenceEqual([0, 1, 2, 2]))
                throw new InvalidOperationException("Equal SQL collapsed distinct source captures or sequential reaching definitions.");
        }
        if (!seq.EvaluationSteps.Where(x => x.Kind == EvaluationStepKind.Selector).Select(x => source.Substring(x.SourceSpan.Start,x.SourceSpan.Length))
            .SequenceEqual(["first()","second()"]) || seq.Variants.Any(v => v.SelectorPath.Length != 2))
            throw new InvalidOperationException("Sequential conditions lost their individual source evaluations.");
        var edits = sites.Take(3).Select(site => CompiledSiteEmitter.TryEmit(compilation,site.Plan!,out var emit,out var reason)
            ? emit : throw new InvalidOperationException(reason)).ToArray();
        RewriteVerifier.Apply(compilation, edits);
        const string filters = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class Filter {
                static int Raw(OrmSession session, Func<bool> enabled, Func<int> value) {
                    var q = Sql.Select(Sql.One()); if (enabled()) q = q.Where(Sql.One().Eq(value())); return q.FirstOrDefault(session);
                }
                static int Field(OrmSession session, Func<bool> enabled, Func<int> value) {
                    var q = Sql.Select(Sql.One()); if (enabled()) q = q.Where(Sql.Two().Eq(Sql.Value(value()))); return q.FirstOrDefault(session);
                }
                static int Replaced(OrmSession session, Func<int> prior, Func<int> next) =>
                    Sql.Select(Sql.One()).Where(Sql.One().Eq(prior())).Where(Sql.Two().Eq(next())).FirstOrDefault(session);
            }
            """;
        var (filteredCompilation, filtersFound) = Analyze(filters, 32);
        if (filtersFound is not [{ Plan.Variants.Length: 2 }, { Plan.Variants.Length: 2 }, { Plan: { Captures.Length: 2 } replaced }])
            throw new InvalidOperationException("Optional filters: " + string.Join(" | ", filtersFound.Select(f => f.Diagnostic?.Message ?? "compiled")));
        foreach (var filter in filtersFound.Take(2).Select(site => site.Plan!))
            if (filter.Variants is not [{ UsedCaptureOrdinals.IsEmpty: true }, { UsedCaptureOrdinals: [0] }] ||
                filter.Variants[0].Templates.Values.Any(t => t.Sql.Contains("WHERE", StringComparison.Ordinal)) ||
                filter.Variants[1].Templates.Values.Any(t => !t.Sql.Contains("WHERE", StringComparison.Ordinal) || t.Parameters.Length != 1))
                throw new InvalidOperationException("An optional filter leaked across its variant boundary.");
        if (replaced.Variants.Single().UsedCaptureOrdinals is not [1] || replaced.Variants.Single().Templates.Values.Any(t => t.Parameters.Length != 1))
            throw new InvalidOperationException("An overwritten filter token reached the final binder.");
        RewriteVerifier.Apply(filteredCompilation, filtersFound.Select(site => CompiledSiteEmitter.TryEmit(filteredCompilation, site.Plan!, out var emit, out var reason)
            ? emit : throw new InvalidOperationException(reason)).ToArray());
        foreach (var (arms, budget, fits) in new[] { (32,32,true), (33,32,false), (33,33,true), (4,3,false) })
        {
            var cases = string.Join(" ", Enumerable.Range(1,arms - 1).Select(i => $"case {i}: q=Sql.Select(Sql.Literal({i})); break;"));
            var text = "using Korda.Orm; using Korda.Orm.Execution; class Budget { static int Test(int k,OrmSession s) { Query<int> q; switch(k) { " +
                cases + " default: q=Sql.Select(Sql.Zero()); break; } return q.Single(s); } }";
            var entry = Analyze(text,budget).Sites.Single();
            if (fits ? entry.Plan?.Variants.Length != arms : entry.Diagnostic?.Code != "ORMPC010")
                throw new InvalidOperationException($"Finite switch {arms} at budget {budget}: {entry.Diagnostic}");
        }
        var many = string.Concat(Enumerable.Repeat("if(test()) q=Sql.Select(Sql.Two());",40));
        var enormous = Analyze("using System;using Korda.Orm;using Korda.Orm.Execution;class Product { int Test(Func<bool> test,OrmSession s) { var q=Sql.Select(Sql.One());" +
            many + "return q.Single(s); } }",1024).Sites.Single();
        if (enormous.Diagnostic?.Code != "ORMPC010") throw new InvalidOperationException("A large selector product bypassed the checked budget.");

        (CSharpCompilation Compilation, ImmutableArray<FrontendSite> Sites) Analyze(string value,int maxVariants)
        {
            var text = SourceText.From(value,Encoding.UTF8,SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text,path:Path.GetFullPath("FiniteQueries.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidOperationException(error.ToString());
            var catalog = MethodBindingCatalog.Core;
            return (compilation,FluentFrontend.Analyze(compilation,tree,tree.FilePath,Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require,profiles,catalog.Bindings,catalog.Matches,default,maxVariants:maxVariants));
        }
    }
}
