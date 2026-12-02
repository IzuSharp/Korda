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
        const string declaredCatalog = "Sql.Catalog(\"cat\").WithSchemas(Sql.Schema(\"first\"), Sql.Schema(\"second\"))";
        const string schema = "Sql.Schema(\"s\").WithContents(domains: new SqlDomain[] { Sql.Domain<int>(\"a\"), Sql.Domain(Sql.Name(\"b\"), SqlTypes.Int32) }, sequences: new ISqlSequenceDeclaration[] { Sql.Sequence(Sql.Name(\"a\")), Sql.Sequence<int>(Sql.Name(\"b\")), Sql.Sequence(Sql.Name(\"d\"), SqlTypes.Int32) })";
        methods.Add(($"{declaredCatalog}.GetSchemas()[1].GetName()", "second"));
        methods.Add(($"{declaredCatalog}.SchemaStream().Count()", 2));
        methods.Add(($"{schema}.GetDomains()[1].GetUnqualifiedName().Last()", "b"));
        methods.Add(($"{schema}.DomainStream().Count()", 2));
        methods.Add(($"{schema}.GetSequences().Length", 3));
        methods.Add(($"{schema}.SequenceStream().Count()", 3));
        methods.Add(($"{schema}.GetSequence(\"b\") is not null", true));
        methods.Add(($"{schema}.GetSequence(Sql.Name(\"absent\")) is null", true));
        methods.Add(("Sql.Domain(Sql.Name(\"no_type\")).BaseType is null", true));
        methods.Add(("Sql.Domain<int>(Sql.Name(\"n\")).Type is not null", true));
        methods.Add(("Sql.Domain(\"typed\", SqlTypes.Int32).GetChecks().Length", 0));
        methods.Add(("Sql.Name(\"s\", \"n\").Parts()[1].Last()", "n"));
        methods.Add(("(int)Sql.Name(\"simple\").As(Sql.Select(Sql.Literal(3))).GetMaterialized()", (int)CteMaterialization.Default));
        methods.Add(("(int)Sql.Name(\"simple\").AsMaterialized(Sql.Select(Sql.Literal(3))).GetMaterialized()", (int)CteMaterialization.Materialized));
        methods.Add(("(int)Sql.Name(\"simple\").AsNotMaterialized(Sql.Select(Sql.Literal(3))).GetMaterialized()", (int)CteMaterialization.NotMaterialized));
        const string output = "Sql.Select(Sql.Literal(10).As(\"a\"), Sql.Literal(23).As(\"b\")).Projection";
        foreach (string key in new[] { "1", "\"b\"", "Sql.Name(\"b\")" })
        {
            methods.Add(($"{output}.Field({key}).TypeDescriptor.Id.Value", "int32"));
            methods.Add(($"{output}.Field({key}, SqlTypes.Int32).TypeDescriptor.Id.Value", "int32"));
            methods.Add(($"{output}.DataType({key}).Id.Value", "int32"));
        }
        methods.Add(($"{output}.Field(Sql.Literal(23).As(\"b\")).TypeDescriptor.Id.Value", "int32"));
        methods.Add(($"{output}.IndexOf(Sql.Literal(23).As(\"b\"))", 1));
        methods.Add(($"{output}.IndexOf(Sql.Name(\"absent\"))", -1));
        methods.Add(($"{output}.IndexOf(\"b\")", 1));
        foreach (string args in new[] { "", "1, 0, 1", "\"a\", \"b\", \"a\"", "Sql.Name(\"a\"), Sql.Name(\"a\"), Sql.Name(\"b\")",
            "new IField[] { Sql.Literal(23).As(\"b\"), Sql.Literal(10).As(\"a\"), Sql.Literal(23).As(\"b\") }" })
            methods.Add(($"{output}.Fields({args}).Length", args.Length == 0 ? 2 : 3));
        methods.Add(($"{output}.FieldStream().Count()", 2));
        methods.Add(($"{output}.FieldsRow().Degree", 2));
        methods.Add(($"{output}.DataTypes()[0].Id.Value", "int32"));
        var source = methods.Select((m, i) =>
            $"object Q{i}(OrmSession s) => Sql.Select(Sql.Literal({m.Query}{(m.Expected is string ? ", SqlTypes.Text" : "")})).Single(s);");
        const string controls = """
            object Missing(OrmSession s) => Sql.Select(Sql.Literal(Sql.RecordType(Sql.Literal(1).As("present")).Type("absent").Name, SqlTypes.Text)).Single(s);
            int Custom(OrmSession s, System.Collections.Generic.IEnumerable<IField> fields) => Sql.Select(Sql.Literal(Sql.RecordType(fields).Fields.Length)).Single(s);
            object WrongType(OrmSession s) => Sql.Select(Sql.Literal(Sql.Select(Sql.Literal(1).As("n"),Sql.Literal(true).As("b"))
                .Projection.Field("b",SqlTypes.Int32).TypeDescriptor.Id.Value, SqlTypes.Text)).Single(s);
            """;
        var text = SourceText.From("using System.Linq; using Korda.Orm; using Korda.Orm.Execution; class Records { " + string.Join("\n", source) + controls + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "ClosedRecords.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != methods.Count + 3 || !sites.Skip(methods.Count).Select(s => s.Diagnostic?.Code)
                .SequenceEqual(["ORMPC008", "ORMPC004", "ORMPC008"]))
            throw new InvalidOperationException("Unexpected record inspection diagnostics: " + string.Join(", ", sites.Skip(methods.Count).Select(s => s.Diagnostic?.Code)));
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
