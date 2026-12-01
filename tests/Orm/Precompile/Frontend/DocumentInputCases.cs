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
    private static string RuntimeKey => "k";
    private static int RuntimeIndex => 1;

    internal static void VerifyDocumentInputs(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles, DocumentInputs(), ["document.captured-access"], "JsonInputs",
            ", JsonText RuntimeJson, JsonbText RuntimeJsonb, string RuntimeKey, int RuntimeIndex");
        const string methods = """
            #nullable enable
            using Korda.Orm; using Korda.Orm.Execution;
            class InputBoundaries
            {
                string? Two(OrmSession s, JsonText document, int index, string key) =>
                    Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonGetElement(document, index), key)).First(s);
                string? Opaque(OrmSession s, Field<JsonText> document, string key) =>
                    Sql.Select(Sql.JsonGetAttributeAsText(document, key)).First(s);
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
            if (sites is not [{ Plan: null, Diagnostic.Code: "ORMPC004" }, { Plan: null, Diagnostic.Code: "ORMPC004" }])
                throw new InvalidDataException("Unexpected diagnostics for unproved JSON input ownership: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
        }
    }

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
