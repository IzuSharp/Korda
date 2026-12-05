using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class ArrayQueryCases
{
    private static JsonText RuntimeJson => JsonText.Parse("{\"k\":[4,7]}");
    private static JsonbText RuntimeJsonb => JsonbText.Parse("{\"k\":[4,7]}");
    private static JsonText? OptionalDocument => RuntimeJson;
    private static string RuntimeKey => "k";
    private static string RuntimePath => "$.k";
    private static int RuntimeIndex => 1;

    internal static void VerifyDocumentInputs(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles, DocumentInputs(), ["document.captured-access"], "JsonInputs",
            ", JsonText RuntimeJson, JsonbText RuntimeJsonb, string RuntimeKey, int RuntimeIndex");
        VerifyCases(basis, profiles, DocumentChangeInputs(), ["document.captured-query", "document.captured-change"], "JsonMutationInputs",
            ", JsonText RuntimeJson, JsonbText RuntimeJsonb, string RuntimePath, int RuntimeIndex");
        VerifyCases(basis, profiles, DocumentMemberInputs(), ["document.captured-constructor"], "JsonMemberInputs",
            ", string RuntimeKey, int RuntimeIndex");
        VerifyCases(basis, profiles, [
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(SqlTypes.NullableText).WithoutWrapper().NullOnEmpty().ErrorOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(SqlTypes.NullableText).WithUnconditionalWrapper().NullOnEmpty().NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(SqlTypes.NullableText).DefaultOnEmpty(Sql.Value(RuntimeKey, SqlTypes.NullableText)).DefaultOnError(Sql.Value(RuntimeKey, SqlTypes.NullableText))))
        ], [], "CapturedQueryDocument", ", JsonText? OptionalDocument, string RuntimeKey");
        VerifyCases(basis, profiles, [
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(SqlTypes.NullableDayToSecond).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(SqlTypes.DayToSecond))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(SqlTypes.NullableTupleId).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(SqlTypes.TupleId))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(SqlXml.Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text))
                .Returning(SqlTypes.NullableReference(SqlXml.Type)).NullOnError()))
        ], [], "PostgresJsonWireTypes", ", JsonText? OptionalDocument, string RuntimePath");
        VerifyCases(basis, profiles, [
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(AdvancedTypeCatalog.Inet.Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text))
                .Returning(AdvancedTypeCatalog.Inet.Type.AsNullable()).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(AdvancedTypeCatalog.Cidr.Type))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text))
                .Returning(AdvancedTypeCatalog.Cidr.Type.AsNullable()).NullOnError()))
        ], [], "PostgresJsonNetworks", ", JsonText? OptionalDocument, string RuntimePath");
        VerifyCases(basis, profiles, [
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(AdvancedTypeCatalog.Int4Range.Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text))
                .Returning(AdvancedTypeCatalog.Int4Range.Type.AsNullable()).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(AdvancedTypeCatalog.Int8Range.Type))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text))
                .Returning(AdvancedTypeCatalog.Int8Range.Type.AsNullable()).NullOnError()))
        ], [], "PostgresJsonIntegerRanges", ", JsonText? OptionalDocument, string RuntimePath");
        VerifyCases(basis, profiles, [
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(AdvancedTypeCatalog.Citext.Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(AdvancedTypeCatalog.Citext.Type.AsNullableReference()))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(AdvancedTypeCatalog.Ltree.Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(AdvancedTypeCatalog.Ltree.Type.AsNullableReference()))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(AdvancedTypeCatalog.Hstore.Type).NullOnError())),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(AdvancedTypeCatalog.Hstore.Type.AsNullableReference()).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(AdvancedTypeCatalog.Hstore.Type).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(AdvancedTypeCatalog.Hstore.Type.AsNullableReference()).NullOnError())),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.k")).Returning(AdvancedTypeCatalog.Hstore.Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text)).Returning(AdvancedTypeCatalog.Hstore.Type.AsNullableReference())))
        ], [], "PostgresJsonExtensions", ", JsonText? OptionalDocument, string RuntimePath");
        VerifyCases(basis, profiles, [
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(Sql.ArrayType(SqlTypes.Int32).Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Value(RuntimePath, SqlTypes.Text))
                .Returning(SqlTypes.Nullable(Sql.ArrayType(SqlTypes.NullableInt32).Type)).NullOnError())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(Sql.ArrayType(SqlTypes.Int64).Type))),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(Sql.ArrayType(SqlTypes.Int64).Type.AsNullable()))),
            Case(() => Sql.Select(Sql.JsonValue(Sql.Value(OptionalDocument), Sql.Literal("$.v"))
                .Returning(SqlTypes.Nullable(Sql.ArrayType(SqlTypes.NullableInt64).Type)).NullOnEmpty())),
            Case(() => Sql.Select(Sql.JsonQuery(Sql.Value(OptionalDocument), Sql.Literal("$.v")).Returning(Sql.ArrayType(SqlTypes.NullableText).Type)))
        ], [], "PostgresJsonArrays", ", JsonText? OptionalDocument, string RuntimePath");
        const string methods = """
            #nullable enable
            using Korda.Orm; using Korda.Orm.Execution;
            class InputBoundaries
            {
                string? Two(OrmSession s, JsonText document, int index, string key) =>
                    Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonGetElement(document, index), key)).First(s);
                JsonText? UnknownDeclaration(OrmSession s, Func<SqlType<int>> read) =>
                    Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), "$.k", 4, read())).First(s);
                DateOnly? ChangedPath(OrmSession s, JsonText? document, bool alternate)
                {
                    var table = Table.Define(Sql.Name("routes"));
                    var selector = table.Column("p", SqlTypes.Text);
                    if (alternate) selector = table.Column("q", SqlTypes.Text);
                    return Sql.Select(Sql.JsonValue(Sql.Value(document), selector).Returning(SqlTypes.NullableDate)).From(table).First(s);
                }
                string? Opaque(OrmSession s, Field<JsonText> document, string key) =>
                    Sql.Select(Sql.JsonGetAttributeAsText(document, key)).First(s);
                object ReassignedDocument(OrmSession s, bool useOther)
                {
                    var rows = Table.Define(Sql.Name("documents"));
                    var source = rows.Column("first", Sql.GetDataType<JsonText?>());
                    if (useOther) source = rows.Column("other", Sql.GetDataType<JsonText?>());
                    return Sql.Select(Sql.JsonQuery(source, rows.Column("selector", SqlTypes.Text))
                        .Returning(SqlTypes.NullableDecimalInteger).NullOnError()).From(rows).FirstAsync(s);
                }
            }
            """;
        var text = SourceText.From(methods, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("JsonInputBoundaries.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 5 || sites.Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("Unexpected diagnostics for unproved JSON input ownership: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
        }
    }

    private static IEnumerable<ArrayCase> DocumentMemberInputs() =>
    [
        Case(() => Sql.Select(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), RuntimeIndex, SqlTypes.Int32)))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.JsonEntry(RuntimeKey, RuntimeIndex, SqlTypes.Int32)))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.JsonEntry(RuntimeKey, Sql.One())))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.JsonEntry(RuntimeKey, Sql.Select(Sql.Two()), SqlTypes.NullableInt32)))),
        Case(() => Sql.Select(Sql.JsonObject(RuntimeKey, Sql.One()))),
        Case(() => Sql.Select(Sql.JsonObjectAgg(RuntimeKey, Sql.One()))),
        Case(() => Sql.Select(Sql.JsonbObject(RuntimeKey, Sql.One()))),
        Case(() => Sql.Select(Sql.JsonbObjectAgg(RuntimeKey, Sql.One()))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.Key(RuntimeKey).Value(Sql.Two())))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.Key(Sql.Literal("k")).Value(RuntimeIndex, SqlTypes.Int32)))),
    ];

    private static IEnumerable<ArrayCase> DocumentChangeInputs() =>
    [
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), RuntimeIndex, SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath, RuntimeIndex, SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath, Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonInsert(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath, Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonKeys(RuntimeJson))),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath))),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath))),
        Case(() => Sql.Select(Sql.JsonRemove(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath))),
        Case(() => Sql.Select(Sql.JsonRemove(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), RuntimeIndex, SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath, RuntimeIndex, SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath, Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonReplace(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath, Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), RuntimeIndex, SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath, RuntimeIndex, SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonObject(Sql.Literal("k"), Sql.One()), RuntimePath, Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonSet(Sql.JsonGetAttribute(Sql.JsonObject(Sql.Literal("d"), Sql.JsonObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath, Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), RuntimeIndex, SqlTypes.Int32).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath, RuntimeIndex, SqlTypes.Int32).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath, Sql.Two()).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbInsert(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath, Sql.Two()).GetJsonInsertPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbKeys(RuntimeJsonb))),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath))),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath))),
        Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath).GetJsonRemovePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbRemove(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath).GetJsonRemovePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), RuntimeIndex, SqlTypes.Int32).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath, RuntimeIndex, SqlTypes.Int32).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath, Sql.Two()).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbReplace(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath, Sql.Two()).GetJsonReplacePath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), Sql.Literal("$.k"), RuntimeIndex, SqlTypes.Int32).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath, RuntimeIndex, SqlTypes.Int32).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbObject(Sql.Literal("k"), Sql.One()), RuntimePath, Sql.Two()).GetJsonSetPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbSet(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.Literal("d"), Sql.JsonbObject(Sql.Literal("k"), Sql.One())), Sql.Literal("d")), RuntimePath, Sql.Two()).GetJsonSetPath().AsField(SqlTypes.Text))),
    ];

    private static IEnumerable<ArrayCase> DocumentInputs() =>
    [
        Case(() => Sql.Select(Sql.JsonGetAttribute(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonGetAttribute(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonGetAttribute(RuntimeJson, Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonGetAttribute(RuntimeJson, RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(RuntimeJson, Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(RuntimeJson, RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonGetElement(Sql.JsonArray(Sql.One(), Sql.Two()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonGetElement(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonArray(Sql.One(), Sql.Two())), Sql.Zero()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonGetElement(RuntimeJson, Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonGetElement(RuntimeJson, RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One(), Sql.Two()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonArray(Sql.One(), Sql.Two())), Sql.Zero()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(RuntimeJson, Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(RuntimeJson, RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(RuntimeJsonb, Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(RuntimeJsonb, RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(RuntimeJsonb, Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(RuntimeJsonb, RuntimeKey))),
        Case(() => Sql.Select(Sql.JsonbGetElement(Sql.JsonbArray(Sql.One(), Sql.Two()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonbGetElement(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbArray(Sql.One(), Sql.Two())), Sql.Zero()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonbGetElement(RuntimeJsonb, Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonbGetElement(RuntimeJsonb, RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbArray(Sql.One(), Sql.Two()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbArray(Sql.One(), Sql.Two())), Sql.Zero()), RuntimeIndex))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(RuntimeJsonb, Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(RuntimeJsonb, RuntimeIndex))),
    ];
}
