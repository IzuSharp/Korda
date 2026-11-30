using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The treatment of SQL NULL entries in a JSON constructor or aggregate.</summary>
public enum JsonNullOption
{
    /// <summary>Use the operation's default.</summary>
    Default,
    /// <summary>Include a JSON null.</summary>
    Null,
    /// <summary>Omit SQL NULL values.</summary>
    Absent
}

/// <summary>The outcome requested for an empty or erroneous SQL/JSON path.</summary>
public enum JsonPathOutcome
{
    /// <summary>Use the server default.</summary>
    Default,
    /// <summary>Produce SQL NULL.</summary>
    Null,
    /// <summary>Raise a SQL error.</summary>
    Error,
    /// <summary>Produce an empty JSON array.</summary>
    EmptyArray,
    /// <summary>Produce an empty JSON object.</summary>
    EmptyObject,
    /// <summary>Use the stored SQL fallback expression.</summary>
    Value
}

public static partial class JsonModelOperations
{
    /// <summary>Reads the fields of a JSON array value constructor.</summary>
    public static ImmutableArray<SqlFieldOperand> GetJsonArrayFields<T>(this Field<T> model) =>
        [.. Array(model.Node, false).Arguments.Select(n => new SqlFieldOperand(n, model.Captured))];
    /// <summary>Replaces the fields of a JSON array value constructor.</summary>
    public static Field<T> WithJsonArrayFields<T>(this Field<T> model, IEnumerable<IField> fields)
    {
        var node = Array(model.Node, false);
        var (args, _, captured) = DocumentArguments.Freeze(fields);
        return new(model.Type, node with { Arguments = args }, captured);
    }
    /// <summary>Recovers the typed single-column query consumed by JSON_ARRAY.</summary>
    public static Query<TValue> GetJsonArraySelect<T,TValue>(this Field<T> model, SqlType<TValue> type) =>
        DocumentQueryModel.Recover((QueryNode)Array(model.Node, true).Arguments[0], type, model.Captured);
    /// <summary>Changes the single-column query consumed by JSON_ARRAY.</summary>
    public static Field<T> WithJsonArraySelect<T,TValue>(this Field<T> model, Query<TValue> query)
    {
        var node = Array(model.Node, true);
        if (query.Projection.Shape.Columns.Length != 1 || query.Projection.Shape.Members is not [{ Kind: ResultMemberKind.Scalar }])
            throw SqlSemanticBuilder.TypeMismatch("Json.ArrayQuery.Column");
        return new(model.Type, node with { Arguments = [query.Node] }, query.Captured);
    }
    /// <summary>Reads object entries, each retaining only its key and value captures.</summary>
    public static ImmutableArray<SqlJsonEntry> GetJsonObjectEntries<T>(this Field<T> model) =>
        [.. Document(model.Node, FunctionId.JsonObject, FunctionId.JsonbObject).Members.Select(m => Entry(m, model.Captured))];
    /// <summary>Replaces a JSON object's ordered entries.</summary>
    public static Field<T> WithJsonObjectEntries<T>(this Field<T> model, IEnumerable<SqlJsonEntry> entries)
    {
        var node = Document(model.Node, FunctionId.JsonObject, FunctionId.JsonbObject);
        var values = entries.Where(e => e.Member != null).ToArray();
        var captured = values.Aggregate(ParameterValues.Empty, (acc, e) => ParameterValues.MergeCaptured(acc, e.Captured));
        return new(model.Type, node with { Members = [.. values.Select(e => e.Member!)] }, captured);
    }
    /// <summary>Reads the key field of a present JSON member.</summary>
    public static SqlFieldOperand GetJsonEntryKey(this SqlJsonEntry entry) =>
        entry.Member is { } member ? new(member.Key, entry.Captured) : throw Invalid();
    /// <summary>Reads the value field of a present JSON member.</summary>
    public static SqlFieldOperand GetJsonEntryValue(this SqlJsonEntry entry) =>
        entry.Member is { } member ? new(member.Value, entry.Captured) : throw Invalid();

    /// <summary>Returns the JSON array aggregate input.</summary>
    public static SqlFieldOperand GetJsonArrayAggField<T>(this Field<T> model) =>
        new(ArrayAgg(model.Node).Arguments[0], model.Captured);
    /// <summary>Replaces the array aggregate input while retaining filters, ordering, DISTINCT and outcomes.</summary>
    public static Field<T> WithJsonArrayAggField<T>(this Field<T> model, IField value)
    {
        var input = QueryProjection.Payload(value);
        var node = ArrayAgg(model.Node) with { Arguments = [input.Node] };
        return new(model.Type, node, ParameterValues.MergeCaptured(ModelCaptures.From(model.Captured, [node with { Arguments = [] }]), input.Captured));
    }
    /// <summary>Reports whether a JSON array aggregate uses DISTINCT input.</summary>
    public static bool GetJsonArrayAggDistinct<T>(this Field<T> model) => ArrayAgg(model.Node).Distinct;
    /// <summary>Returns the key/value pair of the JSON object aggregate.</summary>
    public static SqlJsonEntry GetJsonObjectAggEntry<T>(this Field<T> model) =>
        ObjectAgg(model.Node).Arguments is [var key, var value] ? Entry(new(key, value), model.Captured) : throw Invalid();
    /// <summary>Replaces the input pair of a JSON object aggregate.</summary>
    public static Field<T> WithJsonObjectAggEntry<T>(this Field<T> model, SqlJsonEntry input)
    {
        if (input.Member is not { } member) throw Invalid();
        var node = ObjectAgg(model.Node) with { Arguments = [member.Key, member.Value] };
        return new(model.Type, node, ParameterValues.MergeCaptured(ModelCaptures.From(model.Captured, [node with { Arguments = [] }]), input.Captured));
    }

    /// <summary>Reads the explicit SQL NULL option of JSON constructors and aggregates.</summary>
    public static JsonNullOption GetJsonNullOption<T>(this Field<T> model) => (JsonNullOption)(model.Node switch
    {
        JsonConstructionNode node when IsConstructor(node.Operation) => node.NullPolicy,
        AggregateCallNode node when IsJsonAggregate(node.Operation) => node.DocumentNulls,
        _ => throw Invalid()
    });
    /// <summary>Replaces the SQL NULL option, including resetting the profile default.</summary>
    public static Field<T> WithJsonNullOption<T>(this Field<T> model, JsonNullOption option)
    {
        if (!Enum.IsDefined(option)) throw Invalid();
        _ = model.GetJsonNullOption();
        var policy = (DocumentNullPolicy)option;
        return new(model.Type, model.Node is JsonConstructionNode node ? node with { NullPolicy = policy }
            : ((AggregateCallNode)model.Node) with { DocumentNulls = policy }, model.Captured);
    }
    /// <summary>Reads the underlying JSON constructor or path operation type, independently of RETURNING.</summary>
    public static SqlTypeDescriptor GetJsonBaseType<T>(this Field<T> model) => Options(model.Node).BaseType;
    /// <summary>Changes the base JSON descriptor while preserving an active RETURNING result.</summary>
    public static Field<T> WithJsonBaseType<T,TBase>(this Field<T> model, SqlType<TBase> type)
    {
        var node = Options(model.Node);
        if (type.Descriptor.Id != node.BaseType.Id || type.Descriptor.ClrIdentity != node.BaseType.ClrIdentity ||
            type.Descriptor.Nullability != node.BaseType.Nullability)
            throw SqlSemanticBuilder.TypeMismatch("Json.Model.BaseType");
        if (node.Returning != null) return new(model.Type, node with { BaseType = type.Descriptor }, model.Captured);
        if (type is not SqlType<T> closed) throw SqlSemanticBuilder.TypeMismatch("Json.Model.BaseType");
        DocumentArguments.RequireFallbacks(node, closed.Descriptor);
        return new(closed, node with { BaseType = closed.Descriptor, ResultType = closed.Descriptor }, model.Captured);
    }
    /// <summary>Reads the optional explicit RETURNING descriptor.</summary>
    public static SqlTypeDescriptor? GetJsonReturning<T>(this Field<T> model) => model.Node is AggregateCallNode agg && IsJsonAggregate(agg.Operation)
        ? agg.Returning : Options(model.Node).Returning;
    /// <summary>Clears the explicit RETURNING clause and recovers the exact typed base result.</summary>
    public static Field<TBase> WithoutJsonReturning<T,TBase>(this Field<T> model, SqlType<TBase> type)
    {
        SqlNode node;
        if (model.Node is AggregateCallNode agg && IsJsonAggregate(agg.Operation))
        {
            var expected = agg.Operation is AggregateId.JsonbArrayAgg or AggregateId.JsonbObjectAgg ? Sql.NullableJsonbType.Descriptor : Sql.NullableJsonType.Descriptor;
            SqlSemanticBuilder.RequireMatch(expected, type.Descriptor, "Json.Model.BaseType");
            node = agg with { Returning = null, ResultType = expected };
        }
        else
        {
            var call = Options(model.Node);
            SqlSemanticBuilder.RequireMatch(call.BaseType, type.Descriptor, "Json.Model.BaseType");
            DocumentArguments.RequireFallbacks(call, call.BaseType);
            node = call with { Returning = null, ResultType = call.BaseType };
        }
        return new(type, node, model.Captured);
    }

    private static SqlJsonEntry Entry(DocumentMemberNode member, ParameterValues source) =>
        new(member, ModelCaptures.From(source, [member.Key, member.Value]));
    private static JsonConstructionNode Array(SqlNode model, bool query)
    {
        var node = Document(model, FunctionId.JsonArray, FunctionId.JsonbArray);
        return (node.Arguments is [QueryNode]) == query ? node : throw Invalid();
    }
    private static AggregateCallNode ArrayAgg(SqlNode model) => model is AggregateCallNode
        { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg } node ? node : throw Invalid();
    private static AggregateCallNode ObjectAgg(SqlNode model) => model is AggregateCallNode
        { Operation: AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg } node ? node : throw Invalid();
    private static bool IsConstructor(FunctionId op) => op is FunctionId.JsonArray or FunctionId.JsonbArray or FunctionId.JsonObject or FunctionId.JsonbObject;
    private static bool IsJsonAggregate(AggregateId op) => op is AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg or AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg;
    private static JsonConstructionNode Options(SqlNode model) => model is JsonConstructionNode node &&
        (IsConstructor(node.Operation) || node.Operation is FunctionId.JsonQuery or FunctionId.JsonbQuery or FunctionId.JsonValue or FunctionId.JsonbValue)
        ? node : throw Invalid();
}
