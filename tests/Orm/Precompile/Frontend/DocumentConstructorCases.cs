using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyDocumentConstructors(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        ConstructorBoundaries(basis, profiles);
        DocumentReceiverKinds(basis, profiles);
        DocumentMutationRefusals(basis, profiles);
        VerifyCases(basis, profiles, JsonChangeExamples(), ["document.closed-change"], "JsonChanges");
        VerifyCases(basis, profiles, JsonQueryExamples(), ["document.closed-query"], "JsonQueries");
        VerifyCases(basis, profiles, DocumentConstructors(), ["document.closed-constructor"], "JsonConstructors");
    }

    private static void ConstructorBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class DocumentBoundaries
            {
                object UnknownFields(OrmSession session, Func<IEnumerable<IField>> read) =>
                    Sql.Select(Sql.JsonArray(read())).First(session);
                object UnknownEntries(OrmSession session, Func<SqlJsonEntry[]> read) =>
                    Sql.Select(Sql.JsonObject(read())).First(session);
                object UnknownPath(OrmSession session, Func<Field<string>> read) =>
                    Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One()), read())).First(session);
                object MissingName(OrmSession session) =>
                    Sql.Select(Sql.JsonObject(new IField[] { Sql.One() })).First(session);
                object WrongQueryCarrier(OrmSession session) =>
                    Sql.Select(Sql.JsonObject(Sql.Literal("key"), Sql.Select(Sql.One()), SqlTypes.Int32)).First(session);
                object WrongModel(OrmSession session) =>
                    Sql.Select(Sql.Literal(Sql.One().GetJsonObjectEntries().Length)).First(session);
                object WrongWrapper(OrmSession session) =>
                    Sql.Select(Sql.JsonArray(Sql.One()).WithConditionalWrapper()).First(session);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DocumentBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Any(site => site.Plan is not null) || !sites.Select(site => site.Diagnostic?.Code)
                .SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008", "ORMPC008"]))
                throw new InvalidDataException("Unproved and invalid SQL/JSON constructors changed diagnostics: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
            var failures = new Action[] { () => Sql.JsonObject(new IField[] { Sql.One() }),
                () => Sql.JsonObject(Sql.Literal("key"), Sql.Select(Sql.One()), SqlTypes.Int32), () => Sql.One().GetJsonObjectEntries(),
                () => Sql.JsonArray(Sql.One()).WithConditionalWrapper() };
            foreach (var (site, ordinary) in sites.Skip(3).Zip(failures))
            {
                try { ordinary(); throw new InvalidDataException("A malformed SQL/JSON constructor was accepted."); }
                catch (KordaOrmException error) when (error.Message == site.Diagnostic!.Message) { }
            }
        }
    }

    private static void DocumentReceiverKinds(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var sources = new (string Query, string Kind, bool Base, bool NullOption)[]
        {
            ("Sql.JsonArray(Sql.One())", "jsonarray", true, true),
            ("Sql.JsonArray(Sql.Select(Sql.One()))", "jsonarrayquery", true, true),
            ("Sql.JsonObject(Sql.Literal(\"k\"), Sql.One())", "jsonobject", true, true),
            ("Sql.JsonArrayAgg(Sql.One())", "jsonarrayagg", false, true),
            ("Sql.JsonObjectAgg(Sql.Literal(\"k\"), Sql.One())", "jsonobjectagg", false, true),
            ("Sql.JsonQuery(Sql.JsonArray(Sql.One()), Sql.Literal(\"$\"))", "jsonquery", true, false),
            ("Sql.JsonValue(Sql.JsonArray(Sql.One()), Sql.Literal(\"$[0]\"))", "jsonvalue", true, false)
        };
        var expected = new List<string[]>();
        var bodies = new List<string>();
        foreach (var (document, kind, hasBase, hasNullOption) in sources)
        {
            if (hasNullOption)
            {
                bodies.Add($"object N{bodies.Count}(OrmSession s) => Sql.Select(Sql.Literal((int){document}.WithJsonNullOption(JsonNullOption.Null).GetJsonNullOption())).First(s);");
                expected.Add([$"model.e13.{kind}.replace-onnull", $"model.e13.{kind}.read-onnull"]);
            }
            if (!hasBase) continue;
            string type = hasNullOption ? "JsonText" : "JsonText?";
            bodies.Add($"object B{bodies.Count}(OrmSession s) => Sql.Select(Sql.Literal({document}.WithJsonBaseType(Sql.GetDataType<{type}>()).GetJsonBaseType().Id.Value)).First(s);");
            expected.Add([$"model.e13.{kind}.replace-type", $"model.e13.{kind}.read-type"]);
        }
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" + string.Join("\n", bodies) + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("JsonModelReceivers.cs"));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(source.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        if (sites.Length != expected.Count) throw new InvalidDataException("A JSON model receiver site disappeared.");
        foreach (var (site, operations) in sites.Zip(expected))
            if (site.Plan?.StructuralQuery?.ReceiverOperations.Values.ToHashSet().SetEquals(operations) != true)
                throw new InvalidDataException($"Unresolved JSON model receiver {string.Join(", ", operations)}: {site.Diagnostic}");
    }

    private static IEnumerable<ArrayCase> JsonQueryExamples() =>
    [
        Case(() => Sql.Select(Sql.Literal(Sql.JsonValue(Sql.JsonArray(Sql.One()), Sql.Literal("$[0]"))
            .WithJsonBaseType(Sql.GetDataType<JsonText?>()).GetJsonBaseType().Id.Value))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonbValue(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbArray(Sql.One())), Sql.Zero()), Sql.Literal("$[0]"))
            .WithJsonBaseType(Sql.GetDataType<JsonbText?>()).GetJsonBaseType().Id.Value))),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")))),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")), Sql.Literal("$")))),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithoutWrapper())),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithConditionalWrapper())),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithUnconditionalWrapper())),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithJsonQueryJson(Sql.JsonArray(Sql.One())).GetJsonQueryJson().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithJsonQueryPath(Sql.Literal("$[1]")).GetJsonQueryPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonQuery(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithJsonBaseType(Sql.GetDataType<JsonText?>()).GetJsonBaseType().Id.Value))),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")))),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")), Sql.Literal("$")))),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithoutWrapper())),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithConditionalWrapper())),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithUnconditionalWrapper())),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithJsonQueryJson(Sql.JsonbArray(Sql.One())).GetJsonQueryJson().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithJsonQueryPath(Sql.Literal("$[1]")).GetJsonQueryPath().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonbQuery(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Literal("$")).WithJsonBaseType(Sql.GetDataType<JsonbText?>()).GetJsonBaseType().Id.Value))),
    ];

    private static IEnumerable<ArrayCase> DocumentConstructors() =>
    [
        Case(() => Sql.Select(Sql.Literal((int)Sql.JsonArray(Sql.One()).WithJsonNullOption(JsonNullOption.Absent).GetJsonNullOption()))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonArray(Sql.One()).WithJsonBaseType(Sql.GetDataType<JsonText>()).GetJsonBaseType().Id.Value))),
        Case(() => Sql.Select(Sql.Literal((int)Sql.JsonArray(Sql.Select(Sql.One())).WithJsonNullOption(JsonNullOption.Absent).GetJsonNullOption()))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonArray(Sql.Select(Sql.One())).WithJsonBaseType(Sql.GetDataType<JsonText>()).GetJsonBaseType().Id.Value))),
        Case(() => Sql.Select(Sql.Literal((int)Sql.JsonObject(Sql.Literal("k"), Sql.One()).WithJsonNullOption(JsonNullOption.Absent).GetJsonNullOption()))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonObject(Sql.Literal("k"), Sql.One()).WithJsonBaseType(Sql.GetDataType<JsonText>()).GetJsonBaseType().Id.Value))),
        Case(() => Sql.Select(Sql.Literal((int)Sql.JsonArrayAgg(Sql.One()).WithJsonNullOption(JsonNullOption.Absent).GetJsonNullOption()))),
        Case(() => Sql.Select(Sql.Literal((int)Sql.JsonObjectAgg(Sql.Literal("k"), Sql.One()).WithJsonNullOption(JsonNullOption.Absent).GetJsonNullOption()))),
        Case(() => Sql.Select(Sql.JsonArray(Sql.One(), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonArray((IEnumerable<IField>)[Sql.One(), Sql.Two()]))),
        Case(() => Sql.Select(Sql.JsonArray(Sql.Select(Sql.Two())))),
        Case(() => Sql.Select(Sql.JsonObject(new IField[] { Sql.Two().As("n") }))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()), Sql.NoJsonEntry(SqlTypes.Int32), Sql.NoJsonEntry(Sql.One()), Sql.NoJsonEntry()))),
        Case(() => Sql.Select(Sql.JsonObject((IEnumerable<SqlJsonEntry>)[Sql.JsonEntry(Sql.Literal("n"), Sql.One())]))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.Literal("n"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.Literal("n"), Sql.Select(Sql.Two()), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.JsonArrayAgg(Sql.One()))),
        Case(() => Sql.Select(Sql.JsonArrayAggDistinct(Sql.One()))),
        Case(() => Sql.Select(Sql.JsonObjectAgg(Sql.Two().As("n")))),
        Case(() => Sql.Select(Sql.JsonObjectAgg(Sql.Literal("n"), Sql.One()))),
        Case(() => Sql.Select(Sql.JsonObjectAgg(Sql.JsonEntry(Sql.Literal("n"), Sql.One())))),
        Case(() => Sql.Select(Sql.JsonbArray(Sql.One(), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonbArray((IEnumerable<IField>)[Sql.One(), Sql.Two()]))),
        Case(() => Sql.Select(Sql.JsonbArray(Sql.Select(Sql.Two())))),
        Case(() => Sql.Select(Sql.JsonbObject(new IField[] { Sql.Two().As("n") }))),
        Case(() => Sql.Select(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One()), Sql.NoJsonEntry(SqlTypes.Int32), Sql.NoJsonEntry(Sql.One()), Sql.NoJsonEntry()))),
        Case(() => Sql.Select(Sql.JsonbObject((IEnumerable<SqlJsonEntry>)[Sql.JsonEntry(Sql.Literal("n"), Sql.One())]))),
        Case(() => Sql.Select(Sql.JsonbObject(Sql.Literal("n"), Sql.Two()))),
        Case(() => Sql.Select(Sql.JsonbObject(Sql.Literal("n"), Sql.Select(Sql.Two()), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.JsonbArrayAgg(Sql.One()))),
        Case(() => Sql.Select(Sql.JsonbArrayAggDistinct(Sql.One()))),
        Case(() => Sql.Select(Sql.JsonbObjectAgg(Sql.Two().As("n")))),
        Case(() => Sql.Select(Sql.JsonbObjectAgg(Sql.Literal("n"), Sql.One()))),
        Case(() => Sql.Select(Sql.JsonbObjectAgg(Sql.JsonEntry(Sql.Literal("n"), Sql.One())))),
        Case(() => Sql.Select(Sql.JsonEntry(Sql.Two().As("n")).Key)),
        Case(() => Sql.Select(Sql.JsonEntry(Sql.Literal("n"), Sql.One()).Value)),
        Case(() => Sql.Select(Sql.JsonEntry(Sql.Literal("n"), Sql.One()).GetJsonEntryKey().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonEntry(Sql.Literal("n"), Sql.One()).GetJsonEntryValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.Key(Sql.Literal("n")).Value(Sql.Two()), Sql.Key(Sql.Literal("n")).Value(Sql.Select(Sql.Two()), SqlTypes.NullableInt32)))),
        Case(() => Sql.Select(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.Select(Sql.Two()), SqlTypes.NullableInt32)))),
        Case(() => Sql.Select(Sql.JsonArray(Sql.One()).NullOnNull())),
        Case(() => Sql.Select(Sql.JsonArray(Sql.One()).AbsentOnNull())),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonArray(Sql.One()).WithJsonArrayFields(new IField[] { Sql.Two(), Sql.Zero() }).GetJsonArrayFields().Length))),
        Case(() => Sql.JsonArray(Sql.Select(Sql.One())).WithJsonArraySelect(Sql.Select(Sql.Two())).GetJsonArraySelect(SqlTypes.Int32)),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("n"), Sql.One())).WithJsonObjectEntries((IEnumerable<SqlJsonEntry>)[Sql.NoJsonEntry(), Sql.JsonEntry(Sql.Literal("n"), Sql.One())]).GetJsonObjectEntries().Length))),
        Case(() => Sql.Select(Sql.JsonArrayAgg(Sql.One()).WithJsonArrayAggField(Sql.Two()).GetJsonArrayAggField().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Literal(Sql.JsonArrayAggDistinct(Sql.Two()).GetJsonArrayAggDistinct()))),
        Case(() => Sql.Select(Sql.JsonObjectAgg(Sql.JsonEntry(Sql.Literal("n"), Sql.One())).WithJsonObjectAggEntry(Sql.JsonEntry(Sql.Literal("n"), Sql.Two())).GetJsonObjectAggEntry().GetJsonEntryValue().AsField(SqlTypes.Int32))),
    ];
}
