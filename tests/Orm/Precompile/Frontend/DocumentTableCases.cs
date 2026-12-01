using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    private static readonly DocumentTable RetainedJsonTable = Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]")
        .As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32));
    private static readonly DocumentTable RetainedXmlTable = Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One()))
        .As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32));

    private static SqlXml RuntimeTableXml => SqlXml.ValueOf("<r/>");

    internal static void VerifyDocumentTables(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        DocumentTableBoundaries(basis, profiles);
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(RuntimeJson, "$").As("d", Sql.ForOrdinality("n")))),
            Case(() => Sql.Select(Sql.One()).From(Sql.JsonbTable(RuntimeJsonb, "$").As("d", Sql.ForOrdinality("n")))),
            Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(RuntimeTableXml, SqlXml.Type).As("d", Sql.ForOrdinality("n")))),
            Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").PassingByRef(RuntimeTableXml, SqlXml.Type).As("d", Sql.ForOrdinality("n")))),
            Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").PassingByValue(input: RuntimeTableXml, type: SqlXml.Type).As("d", Sql.ForOrdinality("n")))),
        ], ["document.table-input"], "CapturedDocumentTables", ", JsonText RuntimeJson, JsonbText RuntimeJsonb, SqlXml RuntimeTableXml");
        const string declarations = """
            var RetainedJsonTable = Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]")
                .As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32));
            var RetainedXmlTable = Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One()))
                .As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32));
            """;
        var cases = new Dictionary<ArrayCase, string[]>
        {
            [Case(() => Sql.Select(RetainedJsonTable.Column("n", SqlTypes.NullableInt32)).From(RetainedJsonTable))] = ["nested.json-table.column-reference"],
            [Case(() => Sql.Select(RetainedXmlTable.Column("n", SqlTypes.NullableInt32)).From(RetainedXmlTable))] = ["nested.xml-table.column-reference"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn(Sql.UnquotedName("position")).ForOrdinality())))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.ordinality"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn(Sql.UnquotedName("position")).ForOrdinality())))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.ordinality"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("position").ForOrdinality())))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.ordinality"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("position").ForOrdinality())))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.ordinality"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn(Sql.Literal((int?)2).As("n")))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn(Sql.Literal((int?)2).As("n")))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn((IField)Sql.Literal((int?)2).As("n"), SqlTypes.NullableInt32))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn((IField)Sql.Literal((int?)2).As("n"), SqlTypes.NullableInt32))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn(Sql.UnquotedName("n"), SqlTypes.NullableInt32))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn(Sql.UnquotedName("n"), SqlTypes.NullableInt32))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.ForOrdinality("position"))))] = ["nested.json-table", "nested.json-table.ordinality"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.ForOrdinality("position"))))] = ["nested.xml-table", "nested.xml-table.ordinality"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), Sql.Literal("$[*]")).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonbTable(Sql.JsonbArray(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), Sql.Literal("$[*]")).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonbTable(Sql.JsonbArray(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable(Sql.Literal("/r")).Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).DefaultOnEmpty(Sql.Literal((int?)2)))))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).DefaultOnEmpty(Sql.Literal((int?)2)))))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).DefaultOnError(Sql.Literal((int?)2)))))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).ErrorOnEmpty())))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.Int32).ErrorOnEmpty())))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).ErrorOnError())))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).ErrorOnError())))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).NullOnEmpty())))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).NullOnEmpty())))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.column-outcome"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).NullOnError())))] = ["nested.json-table", "nested.json-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()))), "$[*]").As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).Path("$.n"))))] = ["nested.json-table", "nested.json-table.column-declaration", "nested.json-table.column-path"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").Passing(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32).Path("n"))))] = ["nested.xml-table", "nested.xml-table.column-declaration", "nested.xml-table.column-path"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").PassingByRef(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
            [Case(() => Sql.Select(Sql.One()).From(Sql.XmlTable("/r").PassingByValue(Sql.XmlElement("r", SqlXml.Type, Sql.One())).As("entries", Sql.DocumentColumn("n", SqlTypes.NullableInt32))))] = ["nested.xml-table", "nested.xml-table.column-declaration"],
        };
        VerifyCases(basis, profiles, cases.Keys, ["document.table"], "DocumentTableQueries", receiverRoutes: cases, declarations: declarations);
    }

    private static void DocumentTableBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class DocumentTableBoundaries
            {
                object DynamicPath(OrmSession session, Func<string> path) =>
                    Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.One()), path()).As("d", Sql.ForOrdinality("n"))).First(session);
                object NonNullable(OrmSession session) =>
                    Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.One()), "$[*]").As("d", Sql.DocumentColumn("n", SqlTypes.Int32))).First(session);
                object OrdinalOutcome(OrmSession session) =>
                    Sql.Select(Sql.One()).From(Sql.JsonTable(Sql.JsonArray(Sql.One()), "$[*]").As("d", Sql.ForOrdinality("n").NullOnEmpty())).First(session);
                object ChangedTable(OrmSession session)
                {
                    var table = Sql.JsonTable(Sql.JsonArray(Sql.One()), "$[*]").As("d", Sql.ForOrdinality("n"));
                    table = Sql.JsonTable(Sql.JsonArray(Sql.Two()), "$[*]").As("d", Sql.ForOrdinality("n"));
                    return Sql.Select(table.Column("n", SqlTypes.Int64)).From(table).First(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DocumentTableBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Any(site => site.Plan is not null) ||
                !sites.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004"]))
                throw new InvalidDataException("Unexpected document table diagnostics: " + string.Join(", ", sites.Select(site => site.Diagnostic)));
            Action[] rejected = [() => Sql.JsonTable(Sql.JsonArray(Sql.One()), "$[*]").As("d", Sql.DocumentColumn("n", SqlTypes.Int32)),
                () => Sql.ForOrdinality("n").NullOnEmpty()];
            foreach (var (ordinary, site) in rejected.Zip(sites.Skip(1)))
            {
                try { ordinary(); throw new InvalidDataException("A malformed document table was accepted."); }
                catch (KordaOrmException error) when (error.Message == site.Diagnostic!.Message) { }
            }
        }
    }
}
