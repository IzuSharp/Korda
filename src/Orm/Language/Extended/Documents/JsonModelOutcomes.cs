namespace Korda.Orm;

public static partial class JsonModelOperations
{
    /// <summary>Reads the empty-path behavior of JSON_QUERY or JSON_VALUE.</summary>
    public static JsonPathOutcome GetJsonOnEmpty<T>(this Field<T> model) => (JsonPathOutcome)Path(model.Node).OnEmpty.Policy;
    /// <summary>Reads the error behavior of JSON_QUERY or JSON_VALUE.</summary>
    public static JsonPathOutcome GetJsonOnError<T>(this Field<T> model) => (JsonPathOutcome)Path(model.Node).OnError.Policy;
    /// <summary>Replaces the empty-path behavior and retains the stored fallback operand.</summary>
    public static Field<T> WithJsonOnEmpty<T>(this Field<T> model, JsonPathOutcome policy) => SetPolicy(model, true, policy);
    /// <summary>Replaces the error behavior and retains the stored fallback operand.</summary>
    public static Field<T> WithJsonOnError<T>(this Field<T> model, JsonPathOutcome policy) => SetPolicy(model, false, policy);

    /// <summary>Returns the optional empty-path fallback expression.</summary>
    public static SqlFieldOperand? GetJsonOnEmptyDefault<T>(this Field<T> model) =>
        Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue).OnEmpty.DefaultValue is { } value ? new(value, model.Captured) : null;
    /// <summary>Returns the optional path-error fallback expression.</summary>
    public static SqlFieldOperand? GetJsonOnErrorDefault<T>(this Field<T> model) =>
        Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue).OnError.DefaultValue is { } value ? new(value, model.Captured) : null;
    /// <summary>Stores an empty-path fallback, independently of activating DEFAULT ON EMPTY.</summary>
    public static Field<T> WithJsonOnEmptyDefault<T>(this Field<T> model, Field<T>? value) => SetDefault(model, true, value);
    /// <summary>Stores a path-error fallback, independently of activating DEFAULT ON ERROR.</summary>
    public static Field<T> WithJsonOnErrorDefault<T>(this Field<T> model, Field<T>? value) => SetDefault(model, false, value);

    private static JsonConstructionNode Path(SqlNode model) => model is JsonConstructionNode
        { Operation: FunctionId.JsonValue or FunctionId.JsonbValue or FunctionId.JsonQuery or FunctionId.JsonbQuery } path ? path : throw Invalid();

    private static Field<T> SetPolicy<T>(Field<T> model, bool empty, JsonPathOutcome option)
    {
        var call = Path(model.Node);
        var before = empty ? call.OnEmpty : call.OnError;
        bool query = call.Operation is FunctionId.JsonQuery or FunctionId.JsonbQuery;
        if (!Enum.IsDefined(option) || !query && option is JsonPathOutcome.EmptyArray or JsonPathOutcome.EmptyObject ||
            option == JsonPathOutcome.Value && (query || before.DefaultValue == null))
            throw Invalid();
        var after = before with { Policy = (DocumentOnOutcome)option };
        var updated = empty ? call with { OnEmpty = after } : call with { OnError = after };
        DocumentArguments.RequireFallbacks(updated, model.TypeDescriptor);
        return new(model.Type, updated, model.Captured);
    }

    private static Field<T> SetDefault<T>(Field<T> model, bool empty, Field<T>? value)
    {
        var call = Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue);
        var before = empty ? call.OnEmpty : call.OnError;
        if (value == null && before.Policy == DocumentOnOutcome.Value) throw Invalid();
        if (value != null) SqlSemanticBuilder.RequireMatch(call.ResultType, value.TypeDescriptor, "Json.Default");
        var after = before with { DefaultValue = value?.Node };
        var updated = empty ? call with { OnEmpty = after } : call with { OnError = after };
        return new(model.Type, updated, ParameterValues.MergeCaptured(DocumentArguments.WithoutFallback(call, empty, model.Captured), value?.Captured ?? ParameterValues.Empty));
    }
}
