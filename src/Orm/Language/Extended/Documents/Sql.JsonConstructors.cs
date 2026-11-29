using System.Runtime.CompilerServices;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs one JSON array from all rows of a scalar query.</summary>
    public static Field<JsonText> JsonArray<T>(Query<T> query) => DocumentArrayQuery(query, FunctionId.JsonArray, JsonType);
    /// <summary>Constructs one PostgreSQL JSONB array from all rows of a scalar query.</summary>
    public static Field<JsonbText> JsonbArray<T>(Query<T> query) => DocumentArrayQuery(query, FunctionId.JsonbArray, JsonbType);

    /// <summary>Uses each field's column name or alias as its JSON member name.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<JsonText> JsonObject(params IField[] fields) => JsonObject(NamedJsonEntries(fields));
    /// <summary>Uses each field's column name or alias as its JSONB member name.</summary>
    [OverloadResolutionPriority(-1)]
    public static Field<JsonbText> JsonbObject(params IField[] fields) => JsonbObject(NamedJsonEntries(fields));
    /// <summary>Constructs a JSON object containing one scalar subquery member.</summary>
    public static Field<JsonText> JsonObject<T,TResult>(Field<string> key, Query<T> query, SqlType<TResult> result) =>
        JsonObject(JsonEntry(key, query, result));
    /// <summary>Constructs a JSONB object containing one scalar subquery member.</summary>
    public static Field<JsonbText> JsonbObject<T,TResult>(Field<string> key, Query<T> query, SqlType<TResult> result) =>
        JsonbObject(JsonEntry(key, query, result));

    /// <summary>Omits a member of the declared type from the object, including its key and value slots.</summary>
    public static SqlJsonEntry NoJsonEntry<T>(SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return NoJsonEntry();
    }
    /// <summary>Omits the member without evaluating or capturing its source field.</summary>
    public static SqlJsonEntry NoJsonEntry<T>(Field<T> value) => NoJsonEntry(value.Type);

    private static Field<TDocument> DocumentArrayQuery<T,TDocument>(Query<T> query, FunctionId operation, SqlType<TDocument> result)
    {
        _ = ScalarField(query);
        return new(result, SqlSemanticBuilder.DocumentCall(operation, [], [query.Node], result.Descriptor), query.Captured);
    }

    private static SqlJsonEntry[] NamedJsonEntries(IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return [.. fields.Select(field =>
        {
            var input = QueryProjection.Payload(field);
            var name = input.Node switch
            {
                AliasNode alias => alias.Alias,
                ColumnNode column => column.Name.Segments[^1],
                _ => throw new KordaOrmException("KORM-QUERY-002", "JsonObject", "The JSON object member requires a declared field name.")
            };
            return new SqlJsonEntry(new(Literal(name, SqlTypes.Text).Node, SqlSemanticBuilder.Unalias(input.Node)), input.Captured);
        })];
    }
}

/// <summary>The default value of JSON_VALUE waiting for an ON EMPTY or ON ERROR role.</summary>
public sealed class JsonValueDefaultStep<T>
{
    private readonly Field<T> source;
    private readonly Field<T> fallback;
    internal JsonValueDefaultStep(Field<T> source, Field<T> fallback) => (this.source, this.fallback) = (source, fallback);
    /// <summary>Supplies the default when the path has no value.</summary>
    public Field<T> OnEmpty() => source.DefaultOnEmpty(fallback);
    /// <summary>Supplies the default when the path fails.</summary>
    public Field<T> OnError() => source.DefaultOnError(fallback);
}

public static partial class Sql
{
    /// <summary>Starts the typed DEFAULT clause of a JSON_VALUE expression.</summary>
    public static JsonValueDefaultStep<T> Default<T>(this Field<T> source, Field<T> fallback)
    {
        if (source.Node is not JsonConstructionNode { Operation: FunctionId.JsonValue or FunctionId.JsonbValue })
            throw DocumentOption("DEFAULT requires a JSON_VALUE expression.");
        SqlSemanticBuilder.RequireMatch(source.TypeDescriptor, fallback.TypeDescriptor, "Json.Default");
        return new(source, fallback);
    }
}
