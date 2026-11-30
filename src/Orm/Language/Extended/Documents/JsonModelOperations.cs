namespace Korda.Orm;

/// <summary>Reads or changes the ordered scalar operands of SQL/JSON expressions.</summary>
public static partial class JsonModelOperations
{
    /// <summary>Returns the Field operand of JSON ArrayLength.</summary>
    public static SqlFieldOperand GetJsonArrayLengthField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonArrayLength, FunctionId.JsonbArrayLength).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON ArrayLength.</summary>
    public static Field<T> WithJsonArrayLengthField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonArrayLength, FunctionId.JsonbArrayLength), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON GetAttribute.</summary>
    public static SqlFieldOperand GetJsonGetAttributeField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetAttribute, FunctionId.JsonbGetAttribute).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON GetAttribute.</summary>
    public static Field<T> WithJsonGetAttributeField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetAttribute, FunctionId.JsonbGetAttribute), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Attribute operand of JSON GetAttribute.</summary>
    public static SqlFieldOperand GetJsonGetAttributeAttribute<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetAttribute, FunctionId.JsonbGetAttribute).Arguments[1], model.Captured);

    /// <summary>Replaces the Attribute operand of JSON GetAttribute.</summary>
    public static Field<T> WithJsonGetAttributeAttribute<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetAttribute, FunctionId.JsonbGetAttribute), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON GetAttributeAsText.</summary>
    public static SqlFieldOperand GetJsonGetAttributeAsTextField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetAttributeAsText, FunctionId.JsonbGetAttributeAsText).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON GetAttributeAsText.</summary>
    public static Field<T> WithJsonGetAttributeAsTextField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetAttributeAsText, FunctionId.JsonbGetAttributeAsText), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Attribute operand of JSON GetAttributeAsText.</summary>
    public static SqlFieldOperand GetJsonGetAttributeAsTextAttribute<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetAttributeAsText, FunctionId.JsonbGetAttributeAsText).Arguments[1], model.Captured);

    /// <summary>Replaces the Attribute operand of JSON GetAttributeAsText.</summary>
    public static Field<T> WithJsonGetAttributeAsTextAttribute<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetAttributeAsText, FunctionId.JsonbGetAttributeAsText), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON GetElement.</summary>
    public static SqlFieldOperand GetJsonGetElementField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetElement, FunctionId.JsonbGetElement).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON GetElement.</summary>
    public static Field<T> WithJsonGetElementField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetElement, FunctionId.JsonbGetElement), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Index operand of JSON GetElement.</summary>
    public static SqlFieldOperand GetJsonGetElementIndex<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetElement, FunctionId.JsonbGetElement).Arguments[1], model.Captured);

    /// <summary>Replaces the Index operand of JSON GetElement.</summary>
    public static Field<T> WithJsonGetElementIndex<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetElement, FunctionId.JsonbGetElement), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON GetElementAsText.</summary>
    public static SqlFieldOperand GetJsonGetElementAsTextField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetElementAsText, FunctionId.JsonbGetElementAsText).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON GetElementAsText.</summary>
    public static Field<T> WithJsonGetElementAsTextField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetElementAsText, FunctionId.JsonbGetElementAsText), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Index operand of JSON GetElementAsText.</summary>
    public static SqlFieldOperand GetJsonGetElementAsTextIndex<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonGetElementAsText, FunctionId.JsonbGetElementAsText).Arguments[1], model.Captured);

    /// <summary>Replaces the Index operand of JSON GetElementAsText.</summary>
    public static Field<T> WithJsonGetElementAsTextIndex<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonGetElementAsText, FunctionId.JsonbGetElementAsText), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON Insert.</summary>
    public static SqlFieldOperand GetJsonInsertField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonInsert, FunctionId.JsonbInsert).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON Insert.</summary>
    public static Field<T> WithJsonInsertField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonInsert, FunctionId.JsonbInsert), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Path operand of JSON Insert.</summary>
    public static SqlFieldOperand GetJsonInsertPath<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonInsert, FunctionId.JsonbInsert).Arguments[1], model.Captured);

    /// <summary>Replaces the Path operand of JSON Insert.</summary>
    public static Field<T> WithJsonInsertPath<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonInsert, FunctionId.JsonbInsert), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Value operand of JSON Insert.</summary>
    public static SqlFieldOperand GetJsonInsertValue<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonInsert, FunctionId.JsonbInsert).Arguments[2], model.Captured);

    /// <summary>Replaces the Value operand of JSON Insert.</summary>
    public static Field<T> WithJsonInsertValue<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonInsert, FunctionId.JsonbInsert), model.Captured, 2, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Json operand of JSON KeyExists.</summary>
    public static SqlFieldOperand GetJsonKeyExistsJson(this Condition model) =>
        new(Document(model.Node, FunctionId.JsonKeyExists, FunctionId.JsonbKeyExists).Arguments[0], model.Captured);

    /// <summary>Replaces the Json operand of JSON KeyExists.</summary>
    public static Condition WithJsonKeyExistsJson<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonKeyExists, FunctionId.JsonbKeyExists), model.Captured, 0, value);
        return new(node, captures);
    }

    /// <summary>Returns the Key operand of JSON KeyExists.</summary>
    public static SqlFieldOperand GetJsonKeyExistsKey(this Condition model) =>
        new(Document(model.Node, FunctionId.JsonKeyExists, FunctionId.JsonbKeyExists).Arguments[1], model.Captured);

    /// <summary>Replaces the Key operand of JSON KeyExists.</summary>
    public static Condition WithJsonKeyExistsKey<TValue>(this Condition model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonKeyExists, FunctionId.JsonbKeyExists), model.Captured, 1, value);
        return new(node, captures);
    }

    /// <summary>Returns the Field operand of JSON Keys.</summary>
    public static SqlFieldOperand GetJsonKeysField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonKeys, FunctionId.JsonbKeys).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON Keys.</summary>
    public static Field<T> WithJsonKeysField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonKeys, FunctionId.JsonbKeys), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON Remove.</summary>
    public static SqlFieldOperand GetJsonRemoveField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonRemove, FunctionId.JsonbRemove).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON Remove.</summary>
    public static Field<T> WithJsonRemoveField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonRemove, FunctionId.JsonbRemove), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Path operand of JSON Remove.</summary>
    public static SqlFieldOperand GetJsonRemovePath<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonRemove, FunctionId.JsonbRemove).Arguments[1], model.Captured);

    /// <summary>Replaces the Path operand of JSON Remove.</summary>
    public static Field<T> WithJsonRemovePath<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonRemove, FunctionId.JsonbRemove), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON Replace.</summary>
    public static SqlFieldOperand GetJsonReplaceField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonReplace, FunctionId.JsonbReplace).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON Replace.</summary>
    public static Field<T> WithJsonReplaceField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonReplace, FunctionId.JsonbReplace), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Path operand of JSON Replace.</summary>
    public static SqlFieldOperand GetJsonReplacePath<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonReplace, FunctionId.JsonbReplace).Arguments[1], model.Captured);

    /// <summary>Replaces the Path operand of JSON Replace.</summary>
    public static Field<T> WithJsonReplacePath<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonReplace, FunctionId.JsonbReplace), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Value operand of JSON Replace.</summary>
    public static SqlFieldOperand GetJsonReplaceValue<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonReplace, FunctionId.JsonbReplace).Arguments[2], model.Captured);

    /// <summary>Replaces the Value operand of JSON Replace.</summary>
    public static Field<T> WithJsonReplaceValue<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonReplace, FunctionId.JsonbReplace), model.Captured, 2, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Field operand of JSON Set.</summary>
    public static SqlFieldOperand GetJsonSetField<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonSet, FunctionId.JsonbSet).Arguments[0], model.Captured);

    /// <summary>Replaces the Field operand of JSON Set.</summary>
    public static Field<T> WithJsonSetField<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonSet, FunctionId.JsonbSet), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Path operand of JSON Set.</summary>
    public static SqlFieldOperand GetJsonSetPath<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonSet, FunctionId.JsonbSet).Arguments[1], model.Captured);

    /// <summary>Replaces the Path operand of JSON Set.</summary>
    public static Field<T> WithJsonSetPath<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonSet, FunctionId.JsonbSet), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Value operand of JSON Set.</summary>
    public static SqlFieldOperand GetJsonSetValue<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonSet, FunctionId.JsonbSet).Arguments[2], model.Captured);

    /// <summary>Replaces the Value operand of JSON Set.</summary>
    public static Field<T> WithJsonSetValue<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonSet, FunctionId.JsonbSet), model.Captured, 2, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Json operand of JSON Query.</summary>
    public static SqlFieldOperand GetJsonQueryJson<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonQuery, FunctionId.JsonbQuery).Arguments[0], model.Captured);

    /// <summary>Replaces the Json operand of JSON Query.</summary>
    public static Field<T> WithJsonQueryJson<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonQuery, FunctionId.JsonbQuery), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Path operand of JSON Query.</summary>
    public static SqlFieldOperand GetJsonQueryPath<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonQuery, FunctionId.JsonbQuery).Arguments[1], model.Captured);

    /// <summary>Replaces the Path operand of JSON Query.</summary>
    public static Field<T> WithJsonQueryPath<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonQuery, FunctionId.JsonbQuery), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Json operand of JSON Value.</summary>
    public static SqlFieldOperand GetJsonValueJson<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue).Arguments[0], model.Captured);

    /// <summary>Replaces the Json operand of JSON Value.</summary>
    public static Field<T> WithJsonValueJson<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue), model.Captured, 0, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Returns the Path operand of JSON Value.</summary>
    public static SqlFieldOperand GetJsonValuePath<T>(this Field<T> model) =>
        new(Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue).Arguments[1], model.Captured);

    /// <summary>Replaces the Path operand of JSON Value.</summary>
    public static Field<T> WithJsonValuePath<T,TValue>(this Field<T> model, Field<TValue> value)
    {
        var (node, captures) = Replace(Document(model.Node, FunctionId.JsonValue, FunctionId.JsonbValue), model.Captured, 1, value);
        return new(model.Type, node, captures);
    }

    /// <summary>Reads the tested SQL value from a JSON predicate.</summary>
    public static SqlFieldOperand GetIsJsonField(this Condition model) => new(Tested(model.Node), model.Captured);
    /// <summary>Replaces the tested value while preserving predicate negation.</summary>
    public static Condition WithIsJsonField<T>(this Condition model, Field<T> value)
    {
        Tested(model.Node);
        return model.Node is NotNode ? value.IsNotJson() : value.IsJson();
    }

    private static SqlNode Tested(SqlNode node) => (node is NotNode negated ? negated.Expression : node) is
        PredicateNode { Operation: PredicateOperation.IsJson, Arguments: [var field] } ? field : throw Invalid();
    private static JsonConstructionNode Document(SqlNode node, FunctionId json, FunctionId jsonb) =>
        node is JsonConstructionNode call && (call.Operation == json || call.Operation == jsonb) ? call : throw Invalid();

    private static (JsonConstructionNode, ParameterValues) Replace<T>(JsonConstructionNode node, ParameterValues source, int ordinal, Field<T> value)
    {
        if (SqlSemanticBuilder.RelationalFieldType(node.Arguments[ordinal]) != value.TypeDescriptor)
            throw SqlSemanticBuilder.TypeMismatch("Json.Model.Operand");
        var updated = node with { Arguments = node.Arguments.SetItem(ordinal, value.Node) };
        var retained = ModelCaptures.From(source, [node with { Arguments = node.Arguments.RemoveAt(ordinal) }]);
        return (updated, ParameterValues.MergeCaptured(retained, value.Captured));
    }

    private static KordaOrmException Invalid() =>
        new("KORM-QUERY-004", "Json.Model", "The SQL/JSON expression does not expose the requested operand.");
}
