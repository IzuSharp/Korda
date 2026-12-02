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

internal static partial class RelationColumnCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string derived = "RelationalOperations.AsTable(Sql.Select(Sql.One().As(\"n\")), \"src\")";
        string fragment = "Sql.Fragment(SqliteProfile.Create(), \"(SELECT {0} AS n)\", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }).AsTable(\"fr\",Sql.Select(Sql.One().As(\"n\")).Projection.Shape)";
        var sources = new List<string>();
        foreach (var source in new[] { $"Sql.Lateral({derived})", $"TableSampling.TableSample({derived}, Sql.Literal(100))", fragment })
        {
            var from = source.StartsWith("TableSampling.", StringComparison.Ordinal) ? "t.GetTable()" : "t";
            sources.Add($"var t={source}; return Sql.Select(t.Column(\"n\",SqlTypes.Int32)).From({from}).First(s);");
            sources.Add($"var t={source}; return Sql.Select(Sql.Literal(t.Shape.Columns.Length)).First(s);");
        }
        foreach (var op in new[] { "As", "AsTable" })
            foreach (var expression in new[] { "c => \"r_\"+c.Alias", "(c,i) => i==0 ? \"r_\"+c.Alias : \"other\"" })
                sources.Add($"var t=TableAliases.{op}({derived}, \"renamed\", {expression}); return Sql.Select(t.Column(\"r_n\",SqlTypes.Int32)).From(t).First(s);");
        foreach (var expression in new[] { "c => Sql.Name(\"r_\"+c.Alias)", "(c,i) => i==0 ? Sql.Name(\"r_\"+c.Alias) : Sql.Name(\"other\")" })
            sources.Add($"var t=TableAliases.As({derived}, Sql.Name(\"renamed\"), {expression}); return Sql.Select(t.Column(\"r_n\",SqlTypes.Int32)).From(t).First(s);");
        foreach (var expression in new[] { "c => Sql.One().As(\"r_\"+c.Alias)", "(c,i) => i==0 ? Sql.One().As(\"r_\"+c.Alias) : Sql.One().As(\"other\")" })
            sources.Add($"var t=TableAliases.As({derived}, right, {expression}); return Sql.Select(t.Column(\"r_n\",SqlTypes.Int32)).From(t).First(s);");
        sources.Add("return Sql.Select(Sql.Literal(Sql.RowsFrom(Sql.GenerateSeries(Sql.One(),Sql.Two()),Sql.GenerateSeries(Sql.Two(),Sql.Two())).GetTables().Length)).First(s);");
        sources.Add("return Sql.Select(Sql.One()).From(JoinOperations.UseIndex(left,new string[]{\"idx\"}).GetHintedTable()).First(s);");
        sources.Add("return Sql.Select(Sql.One()).From(JoinOperations.UseIndex(left,new string[]{\"idx\"}).WithHintedTable(right)).First(s);");
        foreach (var factory in new[] { "Unnest", "TableFrom" })
        {
            sources.Add($"return Sql.Select(Sql.One()).From(Sql.{factory}(Sql.ArrayType(SqlTypes.Int32), Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One(), Sql.Two()))).First(s);");
            sources.Add($"return Sql.Select(Sql.One()).From(Sql.{factory}(SqlTypes.Int32, n(), 7)).First(s);");
            sources.Add($"return Sql.Select(Sql.One()).From(Sql.{factory}(SqlTypes.Int32, (System.Collections.Generic.IEnumerable<int>) new int[] {{n(),7}})).First(s);");
        }
        int supported = sources.Count;
        sources.Add($"var t=TableAliases.As({derived}, \"renamed\", c => next()); return Sql.Select(t.Column(\"n\",SqlTypes.Int32)).From(t).First(s);");
        const string tables = "Sql.RowsFrom(Sql.GenerateSeries(Sql.One(),Sql.Two())).GetTables()";
        sources.Add($"return Sql.Select(Sql.One()).From({tables}[n()]).First(s);");
        int invalid = sources.Count;
        sources.Add($"return Sql.Select(Sql.One()).From({tables}[1]).First(s);");
        sources.Add($"var t={fragment}; return Sql.Select(t.Column(\"absent\",SqlTypes.Int32)).From(t).First(s);");
        sources.Add("return Sql.Select(Sql.One()).From(left.GetHintedTable()).First(s);");
        var methods = sources.Select((source, i) => $"int M{i}(OrmSession s, System.Func<string> next, System.Func<int> n) {{ var left=Table.Define(Sql.Name(\"input_rows\")); var right=Table.Define(Sql.Name(\"renamed\")); {source} }}");
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Sources {" + string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RelationColumns.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != sources.Count) throw new InvalidDataException("Lost a relation-column execution.");
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < sites.Length; i++)
        {
            var site = sites[i];
            if (i >= supported)
            {
                var expected = i < invalid ? "ORMPC004" : "ORMPC008";
                if (site.Plan is not null || site.Diagnostic?.Code != expected)
                    throw new InvalidDataException($"{sources[i]}: expected {expected}, got {site.Diagnostic}");
                continue;
            }
            var plan = site.Plan ?? throw new InvalidDataException($"{sources[i]}: {site.Diagnostic?.Code} {site.Diagnostic?.Message}");
            if (plan.Variants.Single().Templates.Count == 0 || plan.Captures.Length != (sources[i].Contains("n()") ? 2 : 0))
                throw new InvalidDataException("Unexpected open relation capture: " + sources[i]);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
