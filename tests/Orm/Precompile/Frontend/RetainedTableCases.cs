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
            var embedded = Sql.SelectDynamic(id,tag).Projection.AsEmbeddable();
            var labels = Sql.EnumLabels(Sql.Name("status"), Sql.Schema("tenant"), (Status.First,"one"), (Status.Last,"Last"));
            var col = Sql.Column(Sql.Name("id"), SqlTypes.Int32);
            var options = new SqlGeneratorContext<int>(System.DateTimeOffset.UnixEpoch, SqlGeneratorStatement.Insert, table, id);
            var generator = new SqlColumnGenerator<int>(ctx => ctx.Field!, SqlGeneratorStatement.Insert);
            var generated = col.WithGeneratedAlwaysAs(generator, options);
            var rawDefault = col.WithDefaultValue(12, SqlTypes.Int32);
            var rawGenerated = col.WithGeneratedAlwaysAs(14, SqlTypes.Int32);
            var converted = table.Column("flag",SqlTypes.Text,"yes-no");
            var converter = StaticConversion<int,string>.Create("yes-no", SqlTypes.Int32, SqlTypes.Text,
                s => s == "yes" ? 1 : 0, n => n == 1 ? "yes" : "no");
            var binding = converted.GetBinding(converter);
            var bound = binding.Bind("yes");
            var statusType = Sql.PostgresType<Status>(PostgresTypeFamily.Enum,Sql.Name("tenant","status"),"enum.labels",static n => n);
            var namedDomain = Sql.Domain(Sql.Name("tenant","amount"),SqlTypes.Int32).AsDomainDataType("domain.base");
            var row = Sql.TableRow(table, Sql.Select(id,tag).Projection);
            var primary = Sql.PrimaryKey(id).WithName(Sql.Name("pk"));
            var unique = Sql.Unique((System.Collections.Generic.IEnumerable<IField>)new IField[]{tag}).WithName(Sql.Name("uk")).WithEnforced(false);
            var info = row.Describe(constraints: new[] { primary, unique }, identity: id, recordVersion: tag, comment: "retained");
            var schema = Sql.Schema("s").WithContents(tables: new[]{ info });
            var indexInfo = row.Describe(constraints: new[] { Sql.Check(Sql.True()), Sql.Check(Sql.False()) },
                indexes: new[] { Sql.CreateIndex(Sql.Name("tenant","idx")).On(table, new IField[] { id }),
                    Sql.CreateUniqueIndex("idx").On(table, new IField[] { tag }) });
            var indexedSchema = Sql.Schema("tenant").WithContents(tables: new[] { indexInfo },
                udts: new SqlCompositeDeclaration[] { Sql.Composite<int>(Sql.Name("tenant","record"), static x => x, Sql.CompositeAttribute("n",SqlTypes.Int32)) });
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
            ("Sql.Name(\"q\").Fields(_ => \"only\").As(Sql.Select(Sql.Literal(1))).GetDerivedColumnList().GetColumnNames()[0].Last()","only"),
            ("Sql.Name(\"q\").Fields((field, index) => index == 0 ? \"first\" : \"last\").As(Sql.Select(Sql.Literal(1),Sql.Literal(2))).GetDerivedColumnList().GetColumnNames()[1].Last()","last"),
            ("options.RenderTime.Year",1970), ("(int)options.Statement",2), ("options.Table is not null",true),
            ("options.Field!.TypeDescriptor.Id.Value","int32"), ("options.Profile is null",true),
            ("generator.Supports(SqlGeneratorStatement.Insert)",true), ("generator.Supports(SqlGeneratorStatement.Update)",false),
            ("generator.Generate(options).TypeDescriptor.Id.Value","int32"),
            ("generated.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32)!.Supports(SqlGeneratorStatement.Insert)",true),
            ("col.GetGeneratedAlwaysAsGenerator(SqlTypes.Int32) is null",true), ("rawDefault.Defaulted()",true), ("rawGenerated.Computed()",true),
            ("(int)tag.GetConverter().NullPolicy",1), ("id.GetBinding().Read(24)",24),
            ("converted.GetConverter(converter).GetFromType().Name","Int32"), ("binding.Conversion.GetToType().Name","String"),
            ("binding.Conversion.Id","yes-no"), ("binding.Read(0)","no"), ("binding.Read(1)","yes"),
            ("bound.TypeDescriptor.Id.Value","int32"), ("namedDomain.GetDomain()!.GetName()","amount"),
            ("AdvancedTypeCatalog.Int4Range.GetDomain() is null",true),
            ("statusType.AsEnumDataType().Descriptor.Id.Value","pg.enum|6:tenant|6:status"),
            ("embedded.IsEmbeddable()",true), ("SqlTypes.Int32.IsEmbeddable()",false),
            ("embedded.Projection.Fields().Length",2), ("embedded.Select().Projection.DataType(1).Id.Value","int32"),
            ("Sql.Select(star.Except(\"tag\")).Projection.Fields().Length",1),
            ("Sql.RecordType(id,tag).GetRow().Degree",2),
            ("labels.LookupLiteral(\"Last\")!.Value == Status.Last",true), ("labels.LookupLiteral(\"one\")!.Value != Status.First",false),
            ("labels.LookupLiteral(\"last\") is null",true), ("labels.LookupLiteral((string?)null) is null",true),
            ("labels.LookupLiteral(\"one\")!.Literal","one"), ("labels.LookupLiteral(\"one\")!.GetName()!","status"),
            ("labels.LookupLiteral(\"one\")!.GetCatalog() is null",true), ("labels.LookupLiteral(\"one\")!.GetSchema()!.GetName()","tenant"),
            ("table.Identity(id).Table is not null",true), ("table.Identity(tag).Field.TypeDescriptor.Id.Value","int32"),
            ("indexInfo.GetChecks().Length",2), ("indexInfo.GetChecks()[0].Condition() is not null",true),
            ("indexInfo.GetIndexes().Length",2), ("indexedSchema.GetIndexes().Length",2),
            ("indexedSchema.GetIndexes(\"idx\").Length",2), ("indexedSchema.GetIndexes(Sql.Name(\"tenant\",\"idx\")).Length",1),
            ("indexedSchema.GetIndexes(\"missing\").Length",0), ("indexedSchema.IndexStream().Count()",2),
            ("indexedSchema.GetUdts().Length",1), ("indexedSchema.GetUdt(\"record\") is not null",true),
            ("indexedSchema.GetUdt(Sql.Name(\"tenant\",\"record\")) is not null",true), ("indexedSchema.GetUdt(\"absent\") is null",true),
            ("indexedSchema.UdtStream().Count()",1),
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
            object WrongConversion(OrmSession s) {
                var t=Table.Define(Sql.Name("t")); var label=t.Column("f",SqlTypes.Text,"other");
                var converter=StaticConversion<int,string>.Create("yes-no",SqlTypes.Int32,SqlTypes.Text,s=>s=="yes"?1:0,n=>n==1?"yes":"no");
                return Sql.Select(Sql.Literal(label.GetBinding(converter).Read(0),SqlTypes.Text)).Single(s);
            }
            object ExternalGenerator(OrmSession s, System.Func<SqlGeneratorContext<int>,Field<int>> callback) {
                var generator = new SqlColumnGenerator<int>(callback);
                return Sql.Select(Sql.Literal(generator.Generate(new(default,SqlGeneratorStatement.Select)).TypeDescriptor.Id.Value, SqlTypes.Text)).Single(s);
            }
            object InvalidGenerator(OrmSession s) {
                var generator = new SqlColumnGenerator<int>(_ => Sql.Literal(8),SqlGeneratorStatement.Insert);
                return Sql.Select(Sql.Literal(generator.Generate(new SqlGeneratorContext<int>(System.DateTimeOffset.UnixEpoch,SqlGeneratorStatement.Update)).TypeDescriptor.Id.Value,SqlTypes.Text)).Single(s);
            }
            object InlineSlot(OrmSession s) => Sql.Select(Sql.Literal(Sql.Column(Sql.Name("n"),SqlTypes.Int32).WithDefaultValue(1,SqlTypes.Int32).Defaulted())).Single(s);
            object WrongOwner(OrmSession s) {
                var t = Table.Define(Sql.Name("items")); var other = Table.Define(Sql.Name("items"));
                var id = other.Column("id", SqlTypes.Int32);
                return Sql.Select(Sql.Literal(t.Asterisk(id).Fields.Length)).Single(s);
            }
            object DuplicateLabels(OrmSession s) =>
                Sql.Select(Sql.Literal(Sql.EnumLabels(Sql.Name("codes"), null, (Status.First,"same"), (Status.Last,"same")).LookupLiteral("same") is null)).Single(s);
            object OpenLabels(OrmSession s, string runtimeLabel) =>
                Sql.Select(Sql.Literal(Sql.EnumLabels(Sql.Name("codes"), null, (Status.First, runtimeLabel)).LookupLiteral("same") is null)).Single(s);
            object OpaqueMapper(OrmSession s, System.Func<IField,string> mapper) =>
                Sql.Select(Sql.Literal(Sql.Name("alias").Fields(mapper).As(Sql.Select(Sql.Literal(1))).GetDerivedColumnList().GetColumnNames().Length)).Single(s);
            object WrongIdentity(OrmSession s) {
                var t = Table.Define(Sql.Name("same")); var other = Table.Define(Sql.Name("same"));
                return Sql.Select(Sql.Literal(t.Identity(other.Column("id", SqlTypes.Int32)).Table is not null)).Single(s);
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
        var source = "using System.Linq; using Korda.Orm; using Korda.Orm.Execution; enum Status : long { First=-3, Last=long.MaxValue } class Metadata {" + string.Join("\n", methods) + controls + "}";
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
        if (sites.Length != examples.Length + 12 ||
            !sites.Skip(examples.Length).Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC008"]))
            throw new InvalidOperationException("Unexpected retained table controls: " + string.Join(",", sites.Skip(examples.Length).Select(s => s.Diagnostic?.Code)) + " Incomplete examples: " +
                string.Join(", ", examples.Zip(sites).Where(c => c.Second.Plan is null).Select(c => c.First.Source + " " + c.Second.Diagnostic?.Code)));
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
