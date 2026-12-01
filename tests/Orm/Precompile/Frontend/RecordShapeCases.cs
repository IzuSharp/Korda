using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class RecordShapeCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var methods = new List<(string Query, object Expected)>();
        for (int degree = 1; degree <= 22; degree++)
        {
            string fields = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i}).As(\"f{i}\")"));
            methods.Add(($"Sql.RecordType({fields}).FieldsIncludingHidden().Fields.Length", degree));
        }
        const string items = "new IField[] { Sql.Literal(3).As(\"key\"), Sql.Literal(true).As(\"flag\"), Sql.Literal(4L).As(\"key\") }";
        string record = $"Sql.RecordType((System.Collections.Generic.IEnumerable<IField>){items})";
        methods.Add(($"Sql.RecordType({items}).Types().Length", 3));
        methods.Add(($"{record}.Types()[2].Name", "Int64"));
        methods.Add(($"{record}.Type(\"key\").Name", "Int32"));
        methods.Add(($"{record}.Type(Sql.Name(\"flag\")).Name", "Boolean"));
        methods.Add(($"{record}.Type(1)!.Name", "Boolean"));
        methods.Add(($"{record}.Type(-1) is null", true));
        methods.Add(($"{record}.Field<int>(\"key\") is not null", true));
        methods.Add(($"{record}.Field<bool>(Sql.Name(\"flag\")) is not null", true));
        methods.Add(($"{record}.Field<long>(3) is not null", false));
        methods.Add(("Sql.RecordType().Fields.Length", 0));
        var source = methods.Select((m, i) =>
            $"object Q{i}(OrmSession s) => Sql.Select(Sql.Literal({m.Query}{(m.Expected is string ? ", SqlTypes.Text" : "")})).Single(s);");
        const string controls = """
            object Missing(OrmSession s) => Sql.Select(Sql.Literal(Sql.RecordType(Sql.Literal(1).As("present")).Type("absent").Name, SqlTypes.Text)).Single(s);
            int Custom(OrmSession s, System.Collections.Generic.IEnumerable<IField> fields) => Sql.Select(Sql.Literal(Sql.RecordType(fields).Fields.Length)).Single(s);
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Records { " + string.Join("\n", source) + controls + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "ClosedRecords.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != methods.Count + 2 || sites[^2].Diagnostic?.Code != "ORMPC008" || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidOperationException("Unexpected record inspection diagnostics: " + string.Join(", ", sites.TakeLast(2).Select(s => s.Diagnostic?.Code)));
        for (int i = 0; i < methods.Count; i++)
        {
            foreach (var profile in profiles)
            {
                var expected = methods[i].Expected switch
                {
                    int number => SqlRenderer.Render(Sql.Select(Sql.Literal(number)), profile.Profile).Id,
                    bool flag => SqlRenderer.Render(Sql.Select(Sql.Literal(flag)), profile.Profile).Id,
                    string name => SqlRenderer.Render(Sql.Select(Sql.Literal(name, SqlTypes.Text)), profile.Profile).Id,
                    _ => throw new InvalidOperationException()
                };
                if (sites[i].Plan?.Variants.Single().Templates[profile.Name].TemplateId != expected)
                    throw new InvalidOperationException(profile.Name + " at " + methods[i].Query + ": " + sites[i].Diagnostic?.Message);
            }
        }
    }
}
