using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    private static JsonbText? OptionalBinaryDocument => RuntimeJsonb;

    internal static void VerifyAdvancedJson(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Json.Value(Sql.Value(RuntimeJson, Sql.GetDataType<JsonText>()), JsonPath.Root))),
            Case(() => Sql.Select(Json.Value(Sql.Value(OptionalDocument, Sql.GetDataType<JsonText?>()), JsonPath.Property("n")))),
            Case(() => Sql.Select(Json.Value(Sql.Value(RuntimeJsonb, Sql.GetDataType<JsonbText>()), JsonPath.Index(0)))),
            Case(() => Sql.Select(Json.Value(Sql.Value(OptionalBinaryDocument, Sql.GetDataType<JsonbText?>()), JsonPath.Property("items").Then(JsonPath.Index(1))))),
            Case(() => Sql.Select(Json.Text(Sql.Value(RuntimeJson, Sql.GetDataType<JsonText>()), JsonPath.Root))),
            Case(() => Sql.Select(Json.Text(Sql.Value(OptionalDocument, Sql.GetDataType<JsonText?>()), JsonPath.Property("n")))),
            Case(() => Sql.Select(Json.Text(Sql.Value(RuntimeJsonb, Sql.GetDataType<JsonbText>()), JsonPath.Index(0)))),
            Case(() => Sql.Select(Json.Text(Sql.Value(OptionalBinaryDocument, Sql.GetDataType<JsonbText?>()), JsonPath.Property("items").Then(JsonPath.Index(1))))),
            Case(() => Sql.Select(Sql.One()).Where(Json.Exists(Sql.Value(RuntimeJson, Sql.GetDataType<JsonText>()), JsonPath.Root))),
            Case(() => Sql.Select(Sql.One()).Where(Json.Exists(Sql.Value(OptionalDocument, Sql.GetDataType<JsonText?>()), JsonPath.Property("n")))),
            Case(() => Sql.Select(Sql.One()).Where(Json.Exists(Sql.Value(RuntimeJsonb, Sql.GetDataType<JsonbText>()), JsonPath.Index(0)))),
            Case(() => Sql.Select(Sql.One()).Where(Json.Exists(Sql.Value(OptionalBinaryDocument, Sql.GetDataType<JsonbText?>()), JsonPath.Property("items").Then(JsonPath.Index(1)))))
        ], ["advanced.closed-json"], "PortableJsonPaths",
            ", JsonText RuntimeJson, JsonText? OptionalDocument, JsonbText RuntimeJsonb, JsonbText? OptionalBinaryDocument");
    }
}
