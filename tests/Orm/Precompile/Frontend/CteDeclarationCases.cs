using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class CteDeclarationCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var methods = new List<(string Source, CteMaterialization Expected)>();
        (string Name, CteMaterialization Mode)[] modes =
            [("As", CteMaterialization.Default), ("AsMaterialized", CteMaterialization.Materialized), ("AsNotMaterialized", CteMaterialization.NotMaterialized)];
        for (int degree = 1; degree <= 22; degree++)
        {
            var fields = Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i})");
            string query = "Sql.Select(" + string.Join(", ", fields) + ")";
            foreach (var (method, mode) in modes)
            {
                bool identifiers = mode == CteMaterialization.Materialized;
                var columns = Enumerable.Range(1, degree)
                    .Select(i => identifiers ? $"Sql.Name(\"c{i}\")" : $"\"c{i}\"");
                methods.Add(($"Sql.Name(\"cte\").Fields({string.Join(", ", columns)}).{method}({query})", mode));
            }
        }
        methods.Add(("Sql.Name(\"cte\").Fields(new string[] {\"a\", \"b\"}).As(Sql.Select(Sql.Literal(1), Sql.Literal(2)))",
            CteMaterialization.Default));
        for (int degree = 1; degree <= 22; degree++)
        {
            string fields = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i})"));
            string query = "Sql.Select(" + fields + ")";
            for (int form = 0; form < 4; form++)
            {
                var (mode, expected) = modes[form % modes.Length];
                string factory = form >= 2 ? "WithRecursive" : "With";
                bool names = (form % 2) == 1;
                string table = names ? "Sql.Name(\"cte\")" : "\"cte\"";
                var columns = Enumerable.Range(1, degree).Select(i => names ? $"Sql.Name(\"name{i}\")" : $"\"name{i}\"");
                methods.Add(($"Sql.{factory}({table}, {string.Join(", ", columns)}).{mode}({query}).Definition", expected));
            }
        }
        foreach (string factory in new[] { "With", "WithRecursive" })
        {
            foreach (string names in new[] { "\"t\"", "Sql.Name(\"t\")", "\"t\", new[]{\"col\"}", "Sql.Name(\"t\"), new[]{Sql.Name(\"col\")}",
                     "\"t\", (System.Collections.Generic.IEnumerable<string>)new[]{\"col\"}",
                     "Sql.Name(\"t\"), (System.Collections.Generic.IEnumerable<SqlName>)new[]{Sql.Name(\"col\")}" })
                foreach (var (mode, expected) in modes)
                    methods.Add(($"Sql.{factory}({names}).{mode}(Sql.Select(Sql.Literal(23))).Definition", expected));
        }
        var source = methods.Select((x, i) => $"object Q{i}(OrmSession s) => Sql.Select(Sql.Literal((int){x.Source}.GetMaterialized())).Single(s);");
        const string checks = """
            object Count(OrmSession s) => Sql.Select(Sql.Literal(Sql.Name("test").Fields(new[]{Sql.Name("a"),Sql.Name("b")}).GetColumnNames().Length)).Single(s);
            object Alias(OrmSession s) => Sql.Select(Sql.Literal(Sql.Name("test").Fields("a","b").As(Sql.Select(Sql.Literal(11),Sql.Literal(22))).GetDerivedColumnList().GetColumnNames()[1].Last(), SqlTypes.Text)).Single(s);
            object Relation(OrmSession s) => Sql.Select(Sql.Literal(Sql.Name("test").Fields("alias").As(Sql.Select(Sql.Literal(3))).GetDerivedColumnList().GetTableName().First(), SqlTypes.Text)).Single(s);
            object WrongDegree(OrmSession s) => Sql.Select(Sql.Literal((int)Sql.Name("q").Fields(new[]{"a","b"}).As(Sql.Select(Sql.Literal(5))).GetMaterialized())).Single(s);
            object Duplicates(OrmSession s) => Sql.Select(Sql.Literal((int)Sql.Name("q").Fields("same","same").As(Sql.Select(Sql.Literal(1),Sql.Literal(2))).GetMaterialized())).Single(s);
            object WrongCoercion(OrmSession s) => Sql.Select(Sql.Literal((int)Sql.Name("q").Fields("x").As(Sql.Select(Sql.Literal(1)).Coerce(Sql.Literal(1L))).GetMaterialized())).Single(s);
            object SideEffect(OrmSession s, int x) => Sql.Select(Sql.Literal((int)Sql.Name("q").Fields("a").As(Sql.Select(Sql.Value(x))).GetMaterialized())).Single(s);
            object Callback(OrmSession s, System.Func<string> label) => Sql.With(new Cte[] {
                Sql.Name("q").Fields(field => label()).As(Sql.Select(Sql.Literal(1))) })
                .SelectFrom(Sql.Name("q"), Sql.Select(Sql.Literal(1).As("a")).Projection).Single(s);
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" + string.Join("\n", source) + checks + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "CteNames.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != methods.Count + 8 || !sites.Skip(methods.Count + 3).Select(s => s.Diagnostic?.Code)
                .SequenceEqual(["ORMPC008", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004"]))
            throw new InvalidOperationException("Invalid CTE declaration diagnostics: " + string.Join(",", sites.Skip(methods.Count).Select(s => s.Diagnostic?.Code)));
        for (int i = 0; i < methods.Count + 3; i++)
        {
            foreach (var profile in profiles)
            {
                var id = i < methods.Count ? SqlRenderer.Render(Sql.Select(Sql.Literal((int)methods[i].Expected)), profile.Profile).Id :
                    i == methods.Count ? SqlRenderer.Render(Sql.Select(Sql.Literal(2)), profile.Profile).Id :
                    SqlRenderer.Render(Sql.Select(Sql.Literal(i == methods.Count + 1 ? "b" : "test", SqlTypes.Text)), profile.Profile).Id;
                if (sites[i].Plan?.Variants.Single().Templates[profile.Name].TemplateId.ToString() != id.ToString())
                    throw new InvalidOperationException(profile.Name + " at " + i + ": " + sites[i].Diagnostic?.Message);
            }
        }
    }
}
