using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ContextBoundaryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using System.Linq.Expressions;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Boundaries {
                private record PrivateItem(int N);
                internal record VisibleItem(int N);
                static void Change(ref Query<int> query) => query = Sql.Select(Sql.Two());
                static void Replace(out Query<int> query) => query = Sql.Select(Sql.Two());
                Expression<Func<int>> Quoted(OrmSession s) => () => Sql.Select(Sql.One()).First(s);
                int EscapedRef(OrmSession s) { var refQuery = Sql.Select(Sql.One()); Change(ref refQuery); return refQuery.First(s); }
                int EscapedOut(OrmSession s) { var outQuery = Sql.Select(Sql.One()); Replace(out outQuery); return outQuery.First(s); }
                int Callback(OrmSession s, Func<Query<int>> makeQuery) => makeQuery().First(s);
                int Hidden(OrmSession s) => Sql.Select(Sql.One()).Where(Sql.Row(Sql.One()).In(
                    SqlRows.ToRowArray(new[] { new PrivateItem(1) }, item => Sql.Value(item.N)))).First(s);
                int Visible(OrmSession s) => Sql.Select(Sql.One()).Where(Sql.Row(Sql.One()).In(
                    SqlRows.ToRowArray(new[] { new VisibleItem(1) }, item => Sql.Value(item.N)))).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Contexts.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new Exception(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        (string Code, string Fragment)[] expected = [
            ("ORMPC013", "Sql.Select(Sql.One()).First(s)"), ("ORMPC003", "refQuery"), ("ORMPC003", "outQuery"),
            ("ORMPC003", "makeQuery()"), ("ORMPC005", "new[] { new PrivateItem(1) }")];
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != expected.Length + 1 || sites[^1].Plan is null)
                throw new Exception("The accessible collector should compile: " + sites.LastOrDefault()?.Diagnostic);
            for (int i = 0; i < expected.Length; i++)
            {
                var diagnostic = sites[i].Diagnostic;
                var span = diagnostic?.Source;
                var actual = span is null ? null : source.Substring(span.Start, span.Length);
                if (sites[i].Plan is not null || diagnostic?.Code != expected[i].Code || actual != expected[i].Fragment ||
                    diagnostic.Severity != (policy == SqlPrecompilePolicy.Auto ? ProtocolSeverity.Info : ProtocolSeverity.Error))
                    throw new Exception($"Context {i} under {policy}: {diagnostic} / {actual}");
            }
        }
    }
}
