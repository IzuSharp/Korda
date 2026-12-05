using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An optional key/value pair of a SQL/JSON object constructor.</summary>
public class SqlJsonEntry
{
    internal DocumentMemberNode? Member { get; }
    internal ParameterValues Captured { get; }
    internal SqlJsonEntry(DocumentMemberNode? member, ParameterValues captured) => (Member, Captured) = (member, captured);
}

/// <summary>A SQL/JSON object member with inspectable, typed key and value expressions.</summary>
public sealed class SqlJsonEntry<T> : SqlJsonEntry
{
    /// <summary>The SQL text expression that supplies the member name.</summary>
    public Field<string> Key { get; }
    /// <summary>The SQL expression that supplies the member value.</summary>
    public Field<T> Value { get; }
    internal SqlJsonEntry(Field<string> key, Field<T> value)
        : base(new(key.Node, value.Node), ParameterValues.MergeCaptured(key.Captured, value.Captured)) => (Key, Value) = (key, value);
}

public static partial class Sql
{
    internal static readonly SqlType<JsonText> JsonType = SqlTypes.Define<JsonText>(
        new(new("json"), typeof(JsonText), SqlNullability.NonNull, new()), static value => { _ = value.ToString(); return value; });
    internal static readonly SqlType<JsonbText> JsonbType = SqlTypes.Define<JsonbText>(
        new(new("pg.jsonb"), typeof(JsonbText), SqlNullability.NonNull, new()), static value => { _ = value.ToString(); return value; });
    internal static readonly SqlType<JsonText?> NullableJsonType = SqlTypes.Nullable(JsonType);
    internal static readonly SqlType<JsonbText?> NullableJsonbType = SqlTypes.Nullable(JsonbType);

    /// <summary>Creates a SQL/JSON member from a typed key and value.</summary>
    public static SqlJsonEntry<T> JsonEntry<T>(Field<string> key, Field<T> value) => new(key, value);

    /// <summary>Captures a member key and retains the supplied value expression.</summary>
    public static SqlJsonEntry<T> JsonEntry<T>(string key, Field<T> value) =>
        JsonEntry(ExpressionOperand.Capture(key, SqlTypes.Text), value);

    /// <summary>Creates a JSON member using the declared projection or column name as its key.</summary>
    public static SqlJsonEntry<T> JsonEntry<T>(Field<T> value)
    {
        var name = value.Node switch
        {
            AliasNode alias => alias.Alias,
            ColumnNode column => column.Name.Segments[^1],
            _ => throw new KordaOrmException("KORM-QUERY-002", "JsonEntry", "The JSON object member requires a declared key.")
        };
        return new(Literal(name, SqlTypes.Text), new Field<T>(value.Type, SqlSemanticBuilder.Unalias(value.Node), value.Captured));
    }

    /// <summary>Omits a member from the JSON object.</summary>
    public static SqlJsonEntry NoJsonEntry() => new(null, ParameterValues.Empty);

    /// <summary>Includes an explicit JSON null when a constructor or aggregate receives SQL NULL.</summary>
    public static Field<T> NullOnNull<T>(this Field<T> source) => DocumentNulls(source, DocumentNullPolicy.Null);

    /// <summary>Omits entries with a SQL NULL value from a JSON constructor or aggregate.</summary>
    public static Field<T> AbsentOnNull<T>(this Field<T> source) => DocumentNulls(source, DocumentNullPolicy.Absent);

    private static Field<T> DocumentNulls<T>(Field<T> source, DocumentNullPolicy policy)
    {
        SqlNode node = source.Node switch
        {
            JsonConstructionNode { Operation: FunctionId.JsonObject or FunctionId.JsonArray or FunctionId.JsonbObject or FunctionId.JsonbArray } n =>
                n with { NullPolicy = policy },
            AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg or AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg } n =>
                n with { DocumentNulls = policy },
            _ => throw DocumentOption("NULL or ABSENT requires a JSON constructor or aggregate.")
        };
        return new(source.Type, node, source.Captured);
    }

    /// <summary>Sets the explicit SQL/JSON RETURNING type.</summary>
    public static Field<TResult> Returning<T,TResult>(this Field<T> source, SqlType<TResult> type)
    {
        return new(type, DocumentReturningNode(source.Node, type.Descriptor), source.Captured);
    }

    internal static SqlNode DocumentReturningNode(SqlNode source, SqlTypeDescriptor type)
    {
        if (source is JsonConstructionNode json) DocumentArguments.RequireFallbacks(json, type);
        return source switch
        {
            JsonConstructionNode { Operation: FunctionId.JsonObject or FunctionId.JsonbObject or FunctionId.JsonArray or FunctionId.JsonbArray
                or FunctionId.JsonQuery or FunctionId.JsonbQuery or FunctionId.JsonValue or FunctionId.JsonbValue } n =>
                n with { ResultType = type, Returning = type },
            AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg or AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg } n =>
                n with { ResultType = type, Returning = type },
            _ => throw DocumentOption("This operation does not support a SQL/JSON RETURNING clause.")
        };
    }

    /// <summary>Specifies an SQL NULL result for an empty SQL/JSON path.</summary>
    public static Field<T> NullOnEmpty<T>(this Field<T> source) => Outcome(source, true, DocumentOnOutcome.Null, null);
    /// <summary>Requires the database to report an empty SQL/JSON path.</summary>
    public static Field<T> ErrorOnEmpty<T>(this Field<T> source) => Outcome(source, true, DocumentOnOutcome.Error, null);
    /// <summary>Uses a typed default expression when a SQL/JSON path is empty.</summary>
    public static Field<T> DefaultOnEmpty<T>(this Field<T> source, Field<T> fallback) => Outcome(source, true, DocumentOnOutcome.Value, fallback);
    /// <summary>Specifies an SQL NULL result for a SQL/JSON path error.</summary>
    public static Field<T> NullOnError<T>(this Field<T> source) => Outcome(source, false, DocumentOnOutcome.Null, null);
    /// <summary>Requires the database to report a SQL/JSON path error.</summary>
    public static Field<T> ErrorOnError<T>(this Field<T> source) => Outcome(source, false, DocumentOnOutcome.Error, null);
    /// <summary>Uses a typed default expression for a SQL/JSON path error.</summary>
    public static Field<T> DefaultOnError<T>(this Field<T> source, Field<T> fallback) => Outcome(source, false, DocumentOnOutcome.Value, fallback);

    private static Field<T> Outcome<T>(Field<T> field, bool empty, DocumentOnOutcome policy, Field<T>? fallback)
    {
        if (field.Node is not JsonConstructionNode { Operation: FunctionId.JsonValue or FunctionId.JsonbValue or
                FunctionId.JsonQuery or FunctionId.JsonbQuery } call)
            throw DocumentOption("This operation does not support an empty or error policy.");
        if (fallback is not null) SqlSemanticBuilder.RequireMatch(field.TypeDescriptor, fallback.TypeDescriptor, "Json.Default");
        var outcome = new DocumentOutcome(policy, fallback?.Node);
        var updated = empty ? call with { OnEmpty = outcome } : call with { OnError = outcome };
        return new(field.Type, updated, ParameterValues.MergeCaptured(DocumentArguments.WithoutFallback(call, empty, field.Captured),
            fallback?.Captured ?? ParameterValues.Empty));
    }

    private static Field<T> DocumentArray<T>(FunctionId operation, SqlType<T> result, IField[] fields)
    {
        var (nodes, _, captured) = DocumentArguments.Freeze(fields);
        return new(result, SqlSemanticBuilder.DocumentCall(operation, [], nodes, result.Descriptor), captured);
    }

    private static Field<T> DocumentObject<T>(FunctionId operation, SqlType<T> result, SqlJsonEntry[] entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var members = ImmutableArray.CreateBuilder<DocumentMemberNode>();
        var captured = ParameterValues.Empty;
        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.Member is { } member) members.Add(member);
            captured = ParameterValues.MergeCaptured(captured, entry.Captured);
        }
        return new(result, SqlSemanticBuilder.DocumentCall(operation, members.ToImmutable(), [], result.Descriptor), captured);
    }

    internal static Field<TResult> JsonOperation<T,TResult>(FunctionId operation, Field<T> document, SqlType<TResult> result, params IField[] arguments)
    {
        if (document.TypeDescriptor.Id.Value is not ("json" or "pg.jsonb"))
            throw SqlSemanticBuilder.TypeMismatch("JSON.Input");
        var (nodes, _, captured) = DocumentArguments.Freeze(arguments);
        var call = SqlSemanticBuilder.DocumentCall(operation, [], nodes.Insert(0, document.Node), result.Descriptor);
        return new(result, call, ParameterValues.MergeCaptured(document.Captured, captured));
    }

    private static Field<T> DocumentAggregate<T>(AggregateId id, SqlType<T> result, bool distinct, params IField[] fields)
    {
        var (nodes, _, captured) = DocumentArguments.Freeze(fields);
        return new(result, SqlSemanticBuilder.AggregateCall(id, nodes, distinct, null, [], result.Descriptor, null), captured);
    }

    private static KordaOrmException DocumentOption(string message) => new("KORM-QUERY-004", "SQL/JSON", message);
}

internal static partial class SqlSemanticBuilder
{
    // jOOQ JSONArray, JSONObject, JSONValue and JSONQuery at 3c58109e7ab69772de75e640852935ee7e284177.
    // SQL NULL policy, JSON data identity, projection type and default expressions have separate structural roles.
    internal static JsonConstructionNode DocumentCall(FunctionId operation, ImmutableArray<DocumentMemberNode> members,
        ImmutableArray<SqlNode> arguments, SqlTypeDescriptor result) =>
        new(operation, members, arguments, DocumentNullPolicy.Default, result, JsonWrapper.Default,
            new(DocumentOnOutcome.Default, null), new(DocumentOnOutcome.Default, null));
}
