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
        Binary(type) || CharacterLimit(type) is not null;

    internal static bool Binary(SqlTypeDescriptor type) =>
        type == SqlTypes.Binary.Descriptor || type == SqlTypes.NullableBinary.Descriptor;

    internal static int? CharacterLimit(SqlTypeDescriptor type)
    {
        if (type.Facets.Length is not int length || length <= 0) return null;
        var unbounded = type with { Facets = type.Facets with { Length = null } };
        return unbounded == SqlTypes.Text.Descriptor || unbounded == SqlTypes.NullableText.Descriptor ? length : null;
    }

    internal static string PostgresType(SqlTypeDescriptor type, SqlProfile profile)
    {
        if (Binary(type)) return "bytea";
        if (CharacterLimit(type) is int length) return FormattableString.Invariant($"varchar({length})");
        if (type == Sql.JsonType.Descriptor || type == Sql.NullableJsonType.Descriptor) return "json";
        if (type == Sql.JsonbType.Descriptor || type == Sql.NullableJsonbType.Descriptor) return "jsonb";
        if (type == SqlTypes.Text.Descriptor || type == SqlTypes.NullableText.Descriptor) return "text";
        throw new KordaOrmException("KORM-DIALECT-001", "json.constructor.returning-type",
            "This SQL/JSON constructor result cannot be serialized to the declared type.") { Profile = profile };
    }

    internal static SqlNode Convert(SqlNode document, SqlTypeDescriptor target) =>
        Binary(target) || CharacterLimit(target) is not null ? new CastNode(document, target, null) { SerializeJsonResult = true } :
        target.Id == SqlTypes.Text.Descriptor.Id ? new CastNode(document, target, null) : document;

    internal static SqlNode Lower(JsonConstructionNode node)
    {
        var target = node.Returning!;
        var json = node with { Returning = null, ResultType = Sql.JsonType.Descriptor };
        return Convert(json, target);
    }
}
