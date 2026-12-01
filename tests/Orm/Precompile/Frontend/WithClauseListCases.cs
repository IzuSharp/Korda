using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class WithClauseListCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string first = "Sql.With(\"first\", \"a\").As(Sql.Select(Sql.Literal(101)))";
        var calls = new List<(string Recipe, int Value)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            string fields = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i})"));
            foreach (bool identifiers in new[] { false, true })
            {
                string name = identifiers ? "Sql.Name(\"next\")" : "\"next\"";
                string aliases = string.Join(", ", Enumerable.Range(1, degree)
                    .Select(i => identifiers ? $"Sql.Name(\"c{i}\")" : $"\"c{i}\""));
                calls.Add(($"{first}.With({name}, {aliases}).As(Sql.Select({fields})).GetCommonTableExpressions().Length", 2));
            }
        }
        foreach (string aliases in new[] { "\"tail\"", "Sql.Name(\"tail\")",
            "\"tail\", new string[] { \"col\" }", "Sql.Name(\"tail\"), new SqlName[] { Sql.Name(\"col\") }",
            "\"tail\", (System.Collections.Generic.IEnumerable<string>)new string[] { \"col\" }",
            "Sql.Name(\"tail\"), (System.Collections.Generic.IEnumerable<SqlName>)new SqlName[] { Sql.Name(\"col\") }" })
            calls.Add(($"{first}.With({aliases}).As(Sql.Select(Sql.Literal(3))).GetCommonTableExpressions().Length", 2));
        string definition = first + ".Definition";
        const string other = "Sql.Name(\"other\").Fields(\"n\").AsMaterialized(Sql.Select(Sql.Literal(3)))";
        string[] definitions = [$"new Cte[] {{ {definition}, {other} }}", $"(System.Collections.Generic.IEnumerable<Cte>)new Cte[] {{ {definition}, {other} }}"];
        foreach (string list in definitions)
        {
            calls.Add(($"Sql.With({list}).GetCommonTableExpressions().Length", 2));
            calls.Add(($"(int)Sql.WithRecursive({list}).GetCommonTableExpressions()[1].GetMaterialized()", (int)CteMaterialization.Materialized));
            calls.Add(($"Sql.With().With({list}).GetCommonTableExpressions().Length", 2));
        }
        calls.Add(($"(int){first}.With({other}).Definition.GetMaterialized()", (int)CteMaterialization.Materialized));
        calls.Add(($"{first}.WithCommonTableExpressions(new Cte[] {{ {other} }}).GetCommonTableExpressions().Length", 1));
        var methods = calls.Select((entry, i) => $"int Read{i}(OrmSession s) => Sql.Select(Sql.Literal({entry.Recipe})).Single(s);");
        const string controls = """
            bool Recursive(OrmSession s) => Sql.Select(Sql.Literal(Sql.With().WithRecursive(true).GetRecursive())).Single(s);
            int Duplicate(OrmSession s) => Sql.Select(Sql.Literal(Sql.With("a", "x").As(Sql.Select(Sql.Literal(1))).With("a", "y").As(Sql.Select(Sql.Literal(1))).GetCommonTableExpressions().Length)).Single(s);
            int Opaque(OrmSession s, System.Collections.Generic.IEnumerable<Cte> items) => Sql.Select(Sql.Literal(Sql.With(items).GetCommonTableExpressions().Length)).Single(s);
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Lists { " + string.Join("\n", methods) + controls + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "CteLists.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != calls.Count + 3 || sites[^2].Diagnostic?.Code != "ORMPC008" || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidOperationException("Unexpected CTE list controls: " + string.Join(", ", sites.TakeLast(3).Select(s => s.Diagnostic?.Code)));
        for (int i = 0; i <= calls.Count; i++)
        {
            foreach (var profile in profiles)
            {
                var expected = i == calls.Count ? SqlRenderer.Render(Sql.Select(Sql.Literal(true)), profile.Profile).Id :
                    SqlRenderer.Render(Sql.Select(Sql.Literal(calls[i].Value)), profile.Profile).Id;
                if (sites[i].Plan?.Variants.Single().Templates[profile.Name].TemplateId != expected)
                    throw new InvalidOperationException(profile.Name + " at " + i + ": " + sites[i].Diagnostic?.Message);
            }
        }
    }
}
