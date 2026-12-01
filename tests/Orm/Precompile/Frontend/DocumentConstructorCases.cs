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
                object MissingName(OrmSession session) =>
                    Sql.Select(Sql.JsonObject(new IField[] { Sql.One() })).First(session);
                object WrongQueryCarrier(OrmSession session) =>
                    Sql.Select(Sql.JsonObject(Sql.Literal("key"), Sql.Select(Sql.One()), SqlTypes.Int32)).First(session);
                object WrongModel(OrmSession session) =>
                    Sql.Select(Sql.Literal(Sql.One().GetJsonObjectEntries().Length)).First(session);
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
                .SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008"]))
                throw new InvalidDataException("Unproved and invalid SQL/JSON constructors changed diagnostics: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
            var failures = new Action[] { () => Sql.JsonObject(new IField[] { Sql.One() }),
                () => Sql.JsonObject(Sql.Literal("key"), Sql.Select(Sql.One()), SqlTypes.Int32), () => Sql.One().GetJsonObjectEntries() };
            foreach (var (site, ordinary) in sites.Skip(2).Zip(failures))
            {
                try { ordinary(); throw new InvalidDataException("A malformed SQL/JSON constructor was accepted."); }
                catch (KordaOrmException error) when (error.Message == site.Diagnostic!.Message) { }
            }
        }
    }

    private static IEnumerable<ArrayCase> DocumentConstructors() =>
    [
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
