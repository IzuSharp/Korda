namespace Korda.Orm;

// jOOQ 3.21.10 JSONArray, JSONArrayQuery and JSONObject retain the constructed document
// when the dialect has no native RETURNING clause. The result descriptor belongs to the outer expression.
internal static class JsonConstructorResult
{
    internal static bool Matches(JsonConstructionNode node) =>
        node.Operation is FunctionId.JsonArray or FunctionId.JsonObject &&
        node.Returning is { } type && Supports(type);

    internal static bool Supports(SqlTypeDescriptor type) => type == Sql.JsonType.Descriptor ||
        type == Sql.NullableJsonType.Descriptor || type == SqlTypes.Text.Descriptor || type == SqlTypes.NullableText.Descriptor ||
        Binary(type);

    internal static bool Binary(SqlTypeDescriptor type) =>
        type == SqlTypes.Binary.Descriptor || type == SqlTypes.NullableBinary.Descriptor;

    internal static string PostgresType(SqlTypeDescriptor type) =>
        Binary(type) ? "bytea" : JsonFunctionWriter.ReturningType(type);

    internal static SqlNode Convert(SqlNode document, SqlTypeDescriptor target) =>
        Binary(target) ? new CastNode(document, target, null) { SerializeJsonAsUtf8 = true } :
        target.Id == SqlTypes.Text.Descriptor.Id ? new CastNode(document, target, null) : document;

    internal static SqlNode Lower(JsonConstructionNode node)
    {
        var target = node.Returning!;
        var json = node with { Returning = null, ResultType = Sql.JsonType.Descriptor };
        return Convert(json, target);
    }
}
