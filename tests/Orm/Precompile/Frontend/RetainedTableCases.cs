using System.Collections.Immutable;
using System.Runtime.Loader;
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

internal static class RetainedTableCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string setup = """
            var table = Table.Define(Sql.Name("tenant", "items"));
            var id = table.Column("id", SqlTypes.Int32);
            var tag = table.Column("tag", SqlTypes.NullableInt32);
            var star = table.Asterisk(id,tag);
            var row = Sql.TableRow(table, Sql.Select(id,tag).Projection);
            var primary = Sql.PrimaryKey(id).WithName(Sql.Name("pk"));
            var unique = Sql.Unique((System.Collections.Generic.IEnumerable<IField>)new IField[]{tag}).WithName(Sql.Name("uk")).WithEnforced(false);
            var info = row.Describe(constraints: new[] { primary, unique }, identity: id, recordVersion: tag, comment: "retained");
            var schema = Sql.Schema("s").WithContents(tables: new[]{ info });
            """;
        (string Source,object Expected)[] examples = [
            ("Sql.Name(\"a\",\"b\").Equals(Sql.Name(\"a\",\"b\"))",true),
            ("Sql.Name(\"a\").Equals(Sql.Name(\"A\"))",false),
            ("Sql.Name(\"a\").Equals((SqlName?)null)",false),
            ("Sql.Name(\"a\",\"b\").GetName()[1]","b"),
            ("Sql.Name(\"a.b\").GetName().Length",1),
            ("Sql.Asterisk().HasKnownShape",false), ("Sql.Asterisk(id,tag).HasKnownShape",true),
            ("Sql.Asterisk().Qualifier is null",true), ("star.Qualifier is not null",true),
            ("star.Except().Fields.Length",2), ("star.Except(\"tag\").Fields[0].TypeDescriptor.Id.Value","int32"),
            ("star.Except(Sql.Name(\"items\",\"tag\")).ExcludedFields.Length",1),
            ("star.Except(id).Fields.Length",1),
            ("star.Except((System.Collections.Generic.IEnumerable<IField>)new IField[]{tag}).ExcludedFields.Length",1),
            ("schema.GetTables().Length",1), ("schema.TableStream().Count()",1),
            ("schema.GetTable(\"items\")!.GetComment()","retained"), ("schema.GetTable(Sql.Name(\"tenant\", \"items\"))!.GetName()","items"),
            ("schema.GetTable(\"absent\") is null",true), ("schema.GetPrimaryKeys().Length",1),
            ("schema.GetPrimaryKeys(\"pk\").Length",1), ("schema.GetPrimaryKeys(Sql.Name(\"other\",\"pk\")).Length",0),
            ("schema.GetUniqueKeys().Length",2), ("schema.GetUniqueKeys(\"other\").Length",0),
            ("schema.GetUniqueKeys(Sql.Name(\"uk\")).Length",1), ("schema.PrimaryKeyStream().Count()",1),
            ("schema.UniqueKeyStream().Count()",2), ("info.GetKeys().Length",2), ("info.GetUniqueKeys().Length",1),
            ("Sql.TableRow(table,Sql.SelectDynamic(id,tag).Projection).Describe(identity:id).Identity is not null",true),
            ("info.GetPrimaryKey()!.IsPrimary()",true), ("info.GetUniqueKeys()[0].Nullable()",true),
            ("info.GetPrimaryKey()!.Nullable()",false), ("info.GetUniqueKeys()[0].Enforced()",false),
            ("info.GetPrimaryKey()!.Name!.Last()","pk"), ("info.GetPrimaryKey()!.Constraint is not null",true),
            ("info.GetPrimaryKey()!.GetFields()[0].TypeDescriptor.Id.Value","int32"),
            ("info.GetUniqueKeys()[0].GetFieldsArray().Length",1),
            ("info.GetPrimaryKey()!.GetTable() is not null",true), ("info.Table is not null",true),
            ("info.Identity!.Field.TypeDescriptor.Id.Value","int32"), ("info.Identity!.Table is not null",true),
            ("info.RecordVersion is not null",true), ("info.RecordTimestamp is null",true),
            ("info.RecordType.Fields.Length",2), ("(int)info.GetTableType()",(int)SqlTableType.Table),
            ("(int)info.Options.Type",(int)SqlTableType.Table), ("id.GetTable() is not null",true),
            ("row.Describe(new[] { Sql.PrimaryKey((System.Collections.Generic.IEnumerable<IField>)new IField[]{id}), Sql.Unique(tag) }).GetKeys().Length",2),
            ("row.Describe(new[] { Sql.PrimaryKey(\"id\"), Sql.Unique(Sql.Name(\"tag\")) }).GetKeys().Length",2),
            ("row.Describe(new[] { Sql.PrimaryKey(Sql.Name(\"id\")), Sql.Unique(\"tag\") }).GetKeys().Length",2)
        ];
        var methods = examples.Select((item, i) =>
            $"public static object Ordinary{i}() {{ {setup} return {item.Source}; }}\n" +
            $"object Q{i}(OrmSession s) {{ {setup} return Sql.Select(Sql.Literal({item.Source}{(item.Expected is string ? ",SqlTypes.Text" : "")})).Single(s); }}");
        const string controls = """
            object WrongOwner(OrmSession s) {
                var t = Table.Define(Sql.Name("items")); var other = Table.Define(Sql.Name("items"));
                var id = other.Column("id", SqlTypes.Int32);
                return Sql.Select(Sql.Literal(t.Asterisk(id).Fields.Length)).Single(s);
            }
            object Reassigned(OrmSession s,bool conditional) {
                var t = Table.Define(Sql.Name("first")); if(conditional)t=Table.Define(Sql.Name("second"));
                return Sql.Select(Sql.Literal(t.Asterisk(t.Column("id",SqlTypes.Int32)).Fields.Length)).Single(s);
            }
            object Inline(OrmSession s) => Sql.Select(Sql.Literal(Table.Define(Sql.Name("inline")).Asterisk().HasKnownShape)).Single(s);
            object Missing(OrmSession s) {
                var t=Table.Define(Sql.Name("items")); var id=t.Column("id",SqlTypes.Int32);
                return Sql.Select(Sql.Literal(t.Asterisk(id).Except("absent").Fields.Length)).Single(s);
            }
            """;
        var source = "using System.Linq; using Korda.Orm; using Korda.Orm.Execution; class Metadata {" + string.Join("\n", methods) + controls + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RetainedTable.cs"));
        var compilation = basis.AddSyntaxTrees(tree).WithAssemblyName("RetainedTableMetadataOracle");
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        using var original = new MemoryStream();
        var emitted = compilation.Emit(original);
        if (!emitted.Success) throw new InvalidOperationException(string.Join("\n", emitted.Diagnostics));
        original.Position = 0;
        var ordinary = AssemblyLoadContext.Default.LoadFromStream(original).GetType("Metadata")!;
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != examples.Length + 4 ||
            !sites.Skip(examples.Length).Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC004", "ORMPC004", "ORMPC008"]))
            throw new InvalidOperationException("Unexpected retained table controls: " + string.Join(",", sites.Skip(examples.Length).Select(s => s.Diagnostic?.Code)));
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < examples.Length; i++)
        {
            var plan = sites[i].Plan ?? throw new InvalidOperationException(examples[i].Source + ": " + sites[i].Diagnostic?.Code + " " + sites[i].Diagnostic?.Message);
            var runtime = ordinary.GetMethod("Ordinary" + i)!.Invoke(null, null);
            if (!Equals(runtime, examples[i].Expected))
                throw new InvalidOperationException(examples[i].Source + " returned " + runtime + " in the ordinary DSL.");
            foreach (var profile in profiles)
            {
                var expected = examples[i].Expected switch
                {
                    int number => SqlRenderer.Render(Sql.Select(Sql.Literal(number)), profile.Profile).Id,
                    bool flag => SqlRenderer.Render(Sql.Select(Sql.Literal(flag)), profile.Profile).Id,
                    string name => SqlRenderer.Render(Sql.Select(Sql.Literal(name, SqlTypes.Text)), profile.Profile).Id,
                    _ => throw new InvalidOperationException()
                };
                if (plan.Variants.Single().Templates[profile.Name].TemplateId != expected) throw new InvalidOperationException(examples[i].Source);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason) || replacement is null)
                throw new InvalidOperationException(examples[i].Source + ": " + reason);
            replacements.Add(replacement);
        }
        _ = RewriteVerifier.Apply(compilation, replacements);
    }
}
