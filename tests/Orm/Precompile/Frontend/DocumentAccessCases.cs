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
    internal static void VerifyDocumentAccess(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles, DocumentAccess(), ["document.closed-access"], "JsonAccess");
        AccessReceivers(basis, profiles);
    }

    private static IEnumerable<ArrayCase> DocumentAccess() =>
    [
        Case(() => Sql.Select(Sql.JsonGetAttribute(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonGetAttribute(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonGetAttribute(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeField(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))).GetJsonGetAttributeField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonGetAttribute(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeAttribute(Sql.Literal("other")).GetJsonGetAttributeAttribute().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonGetElement(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonGetElement(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonArray(Sql.One(), Sql.Two())), Sql.Zero()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonGetElement(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementField(Sql.JsonArray(Sql.One(), Sql.Two())).GetJsonGetElementField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonGetElement(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementIndex(Sql.One()).GetJsonGetElementIndex().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeAsTextField(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))).GetJsonGetAttributeAsTextField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonGetAttributeAsText(Sql.JsonObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeAsTextAttribute(Sql.Literal("other")).GetJsonGetAttributeAsTextAttribute().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonGetElement(Sql.JsonArray(Sql.JsonArray(Sql.One(), Sql.Two())), Sql.Zero()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementAsTextField(Sql.JsonArray(Sql.One(), Sql.Two())).GetJsonGetElementAsTextField().AsField(Sql.GetDataType<JsonText>()))),
        Case(() => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementAsTextIndex(Sql.One()).GetJsonGetElementAsTextIndex().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeField(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))).GetJsonGetAttributeField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbGetAttribute(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeAttribute(Sql.Literal("other")).GetJsonGetAttributeAttribute().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbGetElement(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonbGetElement(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbArray(Sql.One(), Sql.Two())), Sql.Zero()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonbGetElement(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementField(Sql.JsonbArray(Sql.One(), Sql.Two())).GetJsonGetElementField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbGetElement(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementIndex(Sql.One()).GetJsonGetElementIndex().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))), Sql.Zero()), Sql.Literal("k")))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeAsTextField(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One()))).GetJsonGetAttributeAsTextField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbGetAttributeAsText(Sql.JsonbObject(Sql.JsonEntry(Sql.Literal("k"), Sql.One())), Sql.Literal("k"))
            .WithJsonGetAttributeAsTextAttribute(Sql.Literal("other")).GetJsonGetAttributeAsTextAttribute().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbGetElement(Sql.JsonbArray(Sql.JsonbArray(Sql.One(), Sql.Two())), Sql.Zero()), Sql.Zero()))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementAsTextField(Sql.JsonbArray(Sql.One(), Sql.Two())).GetJsonGetElementAsTextField().AsField(Sql.GetDataType<JsonbText>()))),
        Case(() => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbArray(Sql.One(), Sql.Two()), Sql.Zero())
            .WithJsonGetElementAsTextIndex(Sql.One()).GetJsonGetElementAsTextIndex().AsField(SqlTypes.Int32))),
    ];

    private static void AccessReceivers(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string methods = """
            using Korda.Orm; using Korda.Orm.Execution;
            class Receivers
            {
                int Plain(OrmSession s) => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One()), Sql.Zero()).GetJsonGetElementAsTextIndex().AsField(SqlTypes.Int32)).First(s);
                int Binary(OrmSession s) => Sql.Select(Sql.JsonbGetElementAsText(Sql.JsonbArray(Sql.One()), Sql.Zero()).GetJsonGetElementAsTextIndex().AsField(SqlTypes.Int32)).First(s);
                int Invalid(OrmSession s) => Sql.Select(Sql.One().GetJsonGetElementAsTextIndex().AsField(SqlTypes.Int32)).First(s);
                string? WrongField(OrmSession s) => Sql.Select(Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One()), Sql.Zero()).WithJsonGetElementAsTextIndex(Sql.Literal("zero"))).First(s);
            }
            """;
        var text = SourceText.From(methods, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("JsonReceiverCases.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        string wrongModel = Failure(() => Sql.One().GetJsonGetElementAsTextIndex(), "KORM-QUERY-004", "Json.Model");
        string wrongType = Failure(() => Sql.JsonGetElementAsText(Sql.JsonArray(Sql.One()), Sql.Zero())
            .WithJsonGetElementAsTextIndex(Sql.Literal("zero")), "KORM-TYPE-003", "Expression", "Json.Model.Operand");
        if (sites.Length != 4 || sites[0].Plan?.StructuralQuery?.ReceiverOperations.Values.Single() != "model.e13.jsongetelementastext.read-index" ||
            sites[1].Plan?.StructuralQuery?.ReceiverOperations.Values.Single() != "model.e13.jsonbgetelementastext.read-index" ||
            sites[2].Diagnostic is not { Code: "ORMPC008" } modelError || modelError.Message != wrongModel ||
            sites[3].Diagnostic is not { Code: "ORMPC008" } typeError || typeError.Message != wrongType)
            throw new InvalidDataException("The JSON model receiver or its original rejection changed: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
        static string Failure(Func<object> read, string code, string operation, string? expressionPath = null)
        {
            try { _ = read(); }
            catch (KordaOrmException error) when (error.Code == code && error.Operation == operation && error.ExpressionPath == expressionPath) { return error.Message; }
            throw new InvalidDataException("The ordinary SQL/JSON model accepted an invalid operand.");
        }
    }
}
