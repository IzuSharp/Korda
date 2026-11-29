// Typed JSON and JSONB overloads share the same immutable document operations.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs a document array, preserving the order of its inputs.</summary>
    public static Field<JsonText> JsonArray(params IField[] fields) =>
        DocumentArray(FunctionId.JsonArray, JsonType, fields);

    /// <summary>Constructs a document object, preserving the declared member order.</summary>
    public static Field<JsonText> JsonObject(params SqlJsonEntry[] members) =>
        DocumentObject(FunctionId.JsonObject, JsonType, members);

    /// <summary>Aggregates the input values into an ordered document array.</summary>
    public static Field<JsonText?> JsonArrayAgg(IField value) =>
        DocumentAggregate(AggregateId.JsonArrayAgg, NullableJsonType, false, value);

    /// <summary>Aggregates distinct inputs into a document array.</summary>
    public static Field<JsonText?> JsonArrayAggDistinct(IField value) =>
        DocumentAggregate(AggregateId.JsonArrayAgg, NullableJsonType, true, value);

    /// <summary>Aggregates the input key/value pairs into a document object.</summary>
    public static Field<JsonText?> JsonObjectAgg<T>(Field<string> key, Field<T> value) =>
        DocumentAggregate(AggregateId.JsonObjectAgg, NullableJsonType, false, key, value);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonText?> JsonGetAttribute(Field<JsonText> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonGetAttribute, document, NullableJsonType, key);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonText?> JsonGetAttribute(Field<JsonText> document, string key) =>
        JsonGetAttribute(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonGetAttributeAsText(Field<JsonText> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonGetAttributeAsText, document, SqlTypes.NullableText, key);

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonGetAttributeAsText(Field<JsonText> document, string key) =>
        JsonGetAttributeAsText(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonText?> JsonGetElement(Field<JsonText> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonGetElement, document, NullableJsonType, index);

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonText?> JsonGetElement(Field<JsonText> document, int index) =>
        JsonGetElement(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonGetElementAsText(Field<JsonText> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonGetElementAsText, document, SqlTypes.NullableText, index);

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonGetElementAsText(Field<JsonText> document, int index) =>
        JsonGetElementAsText(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonText?> JsonQuery(Field<JsonText> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonQuery, document, NullableJsonType, path);

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonText?> JsonQuery(Field<JsonText> document, string path) =>
        JsonQuery(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonText?> JsonValue(Field<JsonText> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonValue, document, NullableJsonType, path);

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonText?> JsonValue(Field<JsonText> document, string path) =>
        JsonValue(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonText?> JsonRemove(Field<JsonText> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonRemove, document, NullableJsonType, path);

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonText?> JsonRemove(Field<JsonText> document, string path) =>
        JsonRemove(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonKeyExists(Field<JsonText> document, Field<string> key)
    {
        var field = JsonOperation(FunctionId.JsonKeyExists, document, SqlTypes.NullableBoolean, key);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonKeyExists(Field<JsonText> document, string key) =>
        JsonKeyExists(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonExists(Field<JsonText> document, Field<string> path)
    {
        var field = JsonOperation(FunctionId.JsonExists, document, SqlTypes.NullableBoolean, path);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonExists(Field<JsonText> document, string path) =>
        JsonExists(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonSet<T>(Field<JsonText> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonSet, document, NullableJsonType, path, value);

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonSet<T>(Field<JsonText> document, string path, Field<T> value) =>
        JsonSet(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonInsert<T>(Field<JsonText> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonInsert, document, NullableJsonType, path, value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonInsert<T>(Field<JsonText> document, string path, Field<T> value) =>
        JsonInsert(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonReplace<T>(Field<JsonText> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonReplace, document, NullableJsonType, path, value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonReplace<T>(Field<JsonText> document, string path, Field<T> value) =>
        JsonReplace(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Counts the elements of a JSON array.</summary>
    public static Field<int?> JsonArrayLength(Field<JsonText> document) =>
        JsonOperation(FunctionId.JsonArrayLength, document, SqlTypes.NullableInt32);

    /// <summary>Returns the top-level keys of a JSON object.</summary>
    public static Field<JsonText?> JsonKeys(Field<JsonText> document) =>
        JsonOperation(FunctionId.JsonKeys, document, NullableJsonType);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonText?> JsonGetAttribute(Field<JsonText?> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonGetAttribute, document, NullableJsonType, key);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonText?> JsonGetAttribute(Field<JsonText?> document, string key) =>
        JsonGetAttribute(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonGetAttributeAsText(Field<JsonText?> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonGetAttributeAsText, document, SqlTypes.NullableText, key);

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonGetAttributeAsText(Field<JsonText?> document, string key) =>
        JsonGetAttributeAsText(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonText?> JsonGetElement(Field<JsonText?> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonGetElement, document, NullableJsonType, index);

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonText?> JsonGetElement(Field<JsonText?> document, int index) =>
        JsonGetElement(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonGetElementAsText(Field<JsonText?> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonGetElementAsText, document, SqlTypes.NullableText, index);

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonGetElementAsText(Field<JsonText?> document, int index) =>
        JsonGetElementAsText(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonText?> JsonQuery(Field<JsonText?> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonQuery, document, NullableJsonType, path);

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonText?> JsonQuery(Field<JsonText?> document, string path) =>
        JsonQuery(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonText?> JsonValue(Field<JsonText?> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonValue, document, NullableJsonType, path);

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonText?> JsonValue(Field<JsonText?> document, string path) =>
        JsonValue(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonText?> JsonRemove(Field<JsonText?> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonRemove, document, NullableJsonType, path);

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonText?> JsonRemove(Field<JsonText?> document, string path) =>
        JsonRemove(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonKeyExists(Field<JsonText?> document, Field<string> key)
    {
        var field = JsonOperation(FunctionId.JsonKeyExists, document, SqlTypes.NullableBoolean, key);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonKeyExists(Field<JsonText?> document, string key) =>
        JsonKeyExists(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonExists(Field<JsonText?> document, Field<string> path)
    {
        var field = JsonOperation(FunctionId.JsonExists, document, SqlTypes.NullableBoolean, path);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonExists(Field<JsonText?> document, string path) =>
        JsonExists(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonSet<T>(Field<JsonText?> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonSet, document, NullableJsonType, path, value);

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonSet<T>(Field<JsonText?> document, string path, Field<T> value) =>
        JsonSet(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonInsert<T>(Field<JsonText?> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonInsert, document, NullableJsonType, path, value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonInsert<T>(Field<JsonText?> document, string path, Field<T> value) =>
        JsonInsert(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonReplace<T>(Field<JsonText?> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonReplace, document, NullableJsonType, path, value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonText?> JsonReplace<T>(Field<JsonText?> document, string path, Field<T> value) =>
        JsonReplace(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Counts the elements of a JSON array.</summary>
    public static Field<int?> JsonArrayLength(Field<JsonText?> document) =>
        JsonOperation(FunctionId.JsonArrayLength, document, SqlTypes.NullableInt32);

    /// <summary>Returns the top-level keys of a JSON object.</summary>
    public static Field<JsonText?> JsonKeys(Field<JsonText?> document) =>
        JsonOperation(FunctionId.JsonKeys, document, NullableJsonType);

    /// <summary>Constructs a document array, preserving the order of its inputs.</summary>
    public static Field<JsonbText> JsonbArray(params IField[] fields) =>
        DocumentArray(FunctionId.JsonbArray, JsonbType, fields);

    /// <summary>Constructs a document object, preserving the declared member order.</summary>
    public static Field<JsonbText> JsonbObject(params SqlJsonEntry[] members) =>
        DocumentObject(FunctionId.JsonbObject, JsonbType, members);

    /// <summary>Aggregates the input values into an ordered document array.</summary>
    public static Field<JsonbText?> JsonbArrayAgg(IField value) =>
        DocumentAggregate(AggregateId.JsonbArrayAgg, NullableJsonbType, false, value);

    /// <summary>Aggregates distinct inputs into a document array.</summary>
    public static Field<JsonbText?> JsonbArrayAggDistinct(IField value) =>
        DocumentAggregate(AggregateId.JsonbArrayAgg, NullableJsonbType, true, value);

    /// <summary>Aggregates the input key/value pairs into a document object.</summary>
    public static Field<JsonbText?> JsonbObjectAgg<T>(Field<string> key, Field<T> value) =>
        DocumentAggregate(AggregateId.JsonbObjectAgg, NullableJsonbType, false, key, value);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonbText?> JsonbGetAttribute(Field<JsonbText> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonbGetAttribute, document, NullableJsonbType, key);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonbText?> JsonbGetAttribute(Field<JsonbText> document, string key) =>
        JsonbGetAttribute(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonbGetAttributeAsText(Field<JsonbText> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonbGetAttributeAsText, document, SqlTypes.NullableText, key);

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonbGetAttributeAsText(Field<JsonbText> document, string key) =>
        JsonbGetAttributeAsText(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonbText?> JsonbGetElement(Field<JsonbText> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonbGetElement, document, NullableJsonbType, index);

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonbText?> JsonbGetElement(Field<JsonbText> document, int index) =>
        JsonbGetElement(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonbGetElementAsText(Field<JsonbText> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonbGetElementAsText, document, SqlTypes.NullableText, index);

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonbGetElementAsText(Field<JsonbText> document, int index) =>
        JsonbGetElementAsText(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonbText?> JsonbQuery(Field<JsonbText> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonbQuery, document, NullableJsonbType, path);

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonbText?> JsonbQuery(Field<JsonbText> document, string path) =>
        JsonbQuery(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonbText?> JsonbValue(Field<JsonbText> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonbValue, document, NullableJsonbType, path);

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonbText?> JsonbValue(Field<JsonbText> document, string path) =>
        JsonbValue(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonbText?> JsonbRemove(Field<JsonbText> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonbRemove, document, NullableJsonbType, path);

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonbText?> JsonbRemove(Field<JsonbText> document, string path) =>
        JsonbRemove(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonbKeyExists(Field<JsonbText> document, Field<string> key)
    {
        var field = JsonOperation(FunctionId.JsonbKeyExists, document, SqlTypes.NullableBoolean, key);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonbKeyExists(Field<JsonbText> document, string key) =>
        JsonbKeyExists(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonbExists(Field<JsonbText> document, Field<string> path)
    {
        var field = JsonOperation(FunctionId.JsonbExists, document, SqlTypes.NullableBoolean, path);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonbExists(Field<JsonbText> document, string path) =>
        JsonbExists(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbSet<T>(Field<JsonbText> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonbSet, document, NullableJsonbType, path, value);

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbSet<T>(Field<JsonbText> document, string path, Field<T> value) =>
        JsonbSet(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbInsert<T>(Field<JsonbText> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonbInsert, document, NullableJsonbType, path, value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbInsert<T>(Field<JsonbText> document, string path, Field<T> value) =>
        JsonbInsert(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbReplace<T>(Field<JsonbText> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonbReplace, document, NullableJsonbType, path, value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbReplace<T>(Field<JsonbText> document, string path, Field<T> value) =>
        JsonbReplace(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Counts the elements of a JSON array.</summary>
    public static Field<int?> JsonbArrayLength(Field<JsonbText> document) =>
        JsonOperation(FunctionId.JsonbArrayLength, document, SqlTypes.NullableInt32);

    /// <summary>Returns the top-level keys of a JSON object.</summary>
    public static Field<JsonbText?> JsonbKeys(Field<JsonbText> document) =>
        JsonOperation(FunctionId.JsonbKeys, document, NullableJsonbType);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonbText?> JsonbGetAttribute(Field<JsonbText?> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonbGetAttribute, document, NullableJsonbType, key);

    /// <summary>Extracts a JSON object member, preserving a present JSON null.</summary>
    public static Field<JsonbText?> JsonbGetAttribute(Field<JsonbText?> document, string key) =>
        JsonbGetAttribute(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonbGetAttributeAsText(Field<JsonbText?> document, Field<string> key) =>
        JsonOperation(FunctionId.JsonbGetAttributeAsText, document, SqlTypes.NullableText, key);

    /// <summary>Extracts a JSON object member's unquoted text.</summary>
    public static Field<string?> JsonbGetAttributeAsText(Field<JsonbText?> document, string key) =>
        JsonbGetAttributeAsText(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonbText?> JsonbGetElement(Field<JsonbText?> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonbGetElement, document, NullableJsonbType, index);

    /// <summary>Extracts a zero-based JSON array element, preserving JSON null.</summary>
    public static Field<JsonbText?> JsonbGetElement(Field<JsonbText?> document, int index) =>
        JsonbGetElement(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonbGetElementAsText(Field<JsonbText?> document, Field<int> index) =>
        JsonOperation(FunctionId.JsonbGetElementAsText, document, SqlTypes.NullableText, index);

    /// <summary>Extracts a JSON array element's unquoted text.</summary>
    public static Field<string?> JsonbGetElementAsText(Field<JsonbText?> document, int index) =>
        JsonbGetElementAsText(document, ExpressionOperand.Capture(index, SqlTypes.Int32));

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonbText?> JsonbQuery(Field<JsonbText?> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonbQuery, document, NullableJsonbType, path);

    /// <summary>Evaluates a SQL/JSON query path.</summary>
    public static Field<JsonbText?> JsonbQuery(Field<JsonbText?> document, string path) =>
        JsonbQuery(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonbText?> JsonbValue(Field<JsonbText?> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonbValue, document, NullableJsonbType, path);

    /// <summary>Evaluates a SQL/JSON scalar path.</summary>
    public static Field<JsonbText?> JsonbValue(Field<JsonbText?> document, string path) =>
        JsonbValue(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonbText?> JsonbRemove(Field<JsonbText?> document, Field<string> path) =>
        JsonOperation(FunctionId.JsonbRemove, document, NullableJsonbType, path);

    /// <summary>Removes a value at the supplied document path.</summary>
    public static Field<JsonbText?> JsonbRemove(Field<JsonbText?> document, string path) =>
        JsonbRemove(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonbKeyExists(Field<JsonbText?> document, Field<string> key)
    {
        var field = JsonOperation(FunctionId.JsonbKeyExists, document, SqlTypes.NullableBoolean, key);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON key exists.</summary>
    public static Condition JsonbKeyExists(Field<JsonbText?> document, string key) =>
        JsonbKeyExists(document, ExpressionOperand.Capture(key, SqlTypes.Text));

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonbExists(Field<JsonbText?> document, Field<string> path)
    {
        var field = JsonOperation(FunctionId.JsonbExists, document, SqlTypes.NullableBoolean, path);
        return new(field.Node, field.Captured);
    }

    /// <summary>Tests whether the specified JSON path exists.</summary>
    public static Condition JsonbExists(Field<JsonbText?> document, string path) =>
        JsonbExists(document, ExpressionOperand.Capture(path, SqlTypes.Text));

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbSet<T>(Field<JsonbText?> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonbSet, document, NullableJsonbType, path, value);

    /// <summary>Sets a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbSet<T>(Field<JsonbText?> document, string path, Field<T> value) =>
        JsonbSet(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbInsert<T>(Field<JsonbText?> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonbInsert, document, NullableJsonbType, path, value);

    /// <summary>Inserts a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbInsert<T>(Field<JsonbText?> document, string path, Field<T> value) =>
        JsonbInsert(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbReplace<T>(Field<JsonbText?> document, Field<string> path, Field<T> value) =>
        JsonOperation(FunctionId.JsonbReplace, document, NullableJsonbType, path, value);

    /// <summary>Replaces a value at the supplied JSON document path.</summary>
    public static Field<JsonbText?> JsonbReplace<T>(Field<JsonbText?> document, string path, Field<T> value) =>
        JsonbReplace(document, ExpressionOperand.Capture(path, SqlTypes.Text), value);

    /// <summary>Counts the elements of a JSON array.</summary>
    public static Field<int?> JsonbArrayLength(Field<JsonbText?> document) =>
        JsonOperation(FunctionId.JsonbArrayLength, document, SqlTypes.NullableInt32);

    /// <summary>Returns the top-level keys of a JSON object.</summary>
    public static Field<JsonbText?> JsonbKeys(Field<JsonbText?> document) =>
        JsonOperation(FunctionId.JsonbKeys, document, NullableJsonbType);

}
