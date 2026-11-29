namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Captures a typed SQL/JSON object member value.</summary>
    public static SqlJsonEntry<T> JsonEntry<T>(Field<string> key, T value, SqlType<T> type) =>
        JsonEntry(key, ExpressionOperand.Capture(value, type));

    /// <summary>Captures a SQL/JSON object member key and typed value.</summary>
    public static SqlJsonEntry<T> JsonEntry<T>(string key, T value, SqlType<T> type) =>
        JsonEntry(ExpressionOperand.Capture(key, SqlTypes.Text), ExpressionOperand.Capture(value, type));

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonText?> JsonGetAttribute(JsonText document, Field<string> key) =>
        JsonGetAttribute(ExpressionOperand.Capture(document, JsonType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonText?> JsonGetAttribute(JsonText document, string key) =>
        JsonGetAttribute(ExpressionOperand.Capture(document, JsonType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonGetAttributeAsText(JsonText document, Field<string> key) =>
        JsonGetAttributeAsText(ExpressionOperand.Capture(document, JsonType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonGetAttributeAsText(JsonText document, string key) =>
        JsonGetAttributeAsText(ExpressionOperand.Capture(document, JsonType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonText?> JsonGetElement(JsonText document, Field<int> index) =>
        JsonGetElement(ExpressionOperand.Capture(document, JsonType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonText?> JsonGetElement(JsonText document, int index) =>
        JsonGetElement(ExpressionOperand.Capture(document, JsonType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonGetElementAsText(JsonText document, Field<int> index) =>
        JsonGetElementAsText(ExpressionOperand.Capture(document, JsonType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonGetElementAsText(JsonText document, int index) =>
        JsonGetElementAsText(ExpressionOperand.Capture(document, JsonType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Condition JsonKeyExists(JsonText document, Field<string> key) =>
        JsonKeyExists(ExpressionOperand.Capture(document, JsonType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Condition JsonKeyExists(JsonText document, string key) =>
        JsonKeyExists(ExpressionOperand.Capture(document, JsonType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<int?> JsonArrayLength(JsonText document) =>
        JsonArrayLength(ExpressionOperand.Capture(document, JsonType));

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonText?> JsonKeys(JsonText document) =>
        JsonKeys(ExpressionOperand.Capture(document, JsonType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonText?> JsonSet<T>(Field<JsonText> document, string path, T value, SqlType<T> valueType) =>
        JsonSet(document, ExpressionOperand.Capture(path, SqlTypes.Text), ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonText?> JsonSet<T>(Field<JsonText> document, Field<string> path, T value, SqlType<T> valueType) =>
        JsonSet(document, path, ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonText?> JsonReplace<T>(Field<JsonText> document, string path, T value, SqlType<T> valueType) =>
        JsonReplace(document, ExpressionOperand.Capture(path, SqlTypes.Text), ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonText?> JsonReplace<T>(Field<JsonText> document, Field<string> path, T value, SqlType<T> valueType) =>
        JsonReplace(document, path, ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonText?> JsonInsert<T>(Field<JsonText> document, string path, T value, SqlType<T> valueType) =>
        JsonInsert(document, ExpressionOperand.Capture(path, SqlTypes.Text), ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonText?> JsonInsert<T>(Field<JsonText> document, Field<string> path, T value, SqlType<T> valueType) =>
        JsonInsert(document, path, ExpressionOperand.Capture(value, valueType));

    /// <summary>Creates a single-member SQL/JSON object from a key and value.</summary>
    public static Field<JsonText> JsonObject<T>(Field<string> key, Field<T> value) =>
        JsonObject(JsonEntry(key, value));

    /// <summary>Captures the name of a SQL/JSON object member.</summary>
    public static Field<JsonText> JsonObject<T>(string key, Field<T> value) =>
        JsonObject(JsonEntry(key, value));

    /// <summary>Creates an object from the enumerated entries, freezing their order.</summary>
    public static Field<JsonText> JsonObject(IEnumerable<SqlJsonEntry> entries) =>
        JsonObject(entries.ToArray());

    /// <summary>Creates an array from the enumerated fields, freezing their order.</summary>
    public static Field<JsonText> JsonArray(IEnumerable<IField> fields) =>
        JsonArray(fields.ToArray());

    /// <summary>Aggregates a declared JSON member.</summary>
    public static Field<JsonText?> JsonObjectAgg<T>(SqlJsonEntry<T> member) =>
        JsonObjectAgg(member.Key, member.Value);

    /// <summary>Aggregates a field using its declared SQL name.</summary>
    public static Field<JsonText?> JsonObjectAgg<T>(Field<T> value) =>
        JsonObjectAgg(JsonEntry(value));

    /// <summary>Captures the name of the aggregated member.</summary>
    public static Field<JsonText?> JsonObjectAgg<T>(string key, Field<T> value) =>
        JsonObjectAgg(ExpressionOperand.Capture(key, SqlTypes.Text), value);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonbText?> JsonbGetAttribute(JsonbText document, Field<string> key) =>
        JsonbGetAttribute(ExpressionOperand.Capture(document, JsonbType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonbText?> JsonbGetAttribute(JsonbText document, string key) =>
        JsonbGetAttribute(ExpressionOperand.Capture(document, JsonbType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonbGetAttributeAsText(JsonbText document, Field<string> key) =>
        JsonbGetAttributeAsText(ExpressionOperand.Capture(document, JsonbType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonbGetAttributeAsText(JsonbText document, string key) =>
        JsonbGetAttributeAsText(ExpressionOperand.Capture(document, JsonbType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonbText?> JsonbGetElement(JsonbText document, Field<int> index) =>
        JsonbGetElement(ExpressionOperand.Capture(document, JsonbType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonbText?> JsonbGetElement(JsonbText document, int index) =>
        JsonbGetElement(ExpressionOperand.Capture(document, JsonbType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonbGetElementAsText(JsonbText document, Field<int> index) =>
        JsonbGetElementAsText(ExpressionOperand.Capture(document, JsonbType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<string?> JsonbGetElementAsText(JsonbText document, int index) =>
        JsonbGetElementAsText(ExpressionOperand.Capture(document, JsonbType), index);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Condition JsonbKeyExists(JsonbText document, Field<string> key) =>
        JsonbKeyExists(ExpressionOperand.Capture(document, JsonbType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Condition JsonbKeyExists(JsonbText document, string key) =>
        JsonbKeyExists(ExpressionOperand.Capture(document, JsonbType), key);

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<int?> JsonbArrayLength(JsonbText document) =>
        JsonbArrayLength(ExpressionOperand.Capture(document, JsonbType));

    /// <summary>Captures a document value into one typed parameter.</summary>
    public static Field<JsonbText?> JsonbKeys(JsonbText document) =>
        JsonbKeys(ExpressionOperand.Capture(document, JsonbType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonbText?> JsonbSet<T>(Field<JsonbText> document, string path, T value, SqlType<T> valueType) =>
        JsonbSet(document, ExpressionOperand.Capture(path, SqlTypes.Text), ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonbText?> JsonbSet<T>(Field<JsonbText> document, Field<string> path, T value, SqlType<T> valueType) =>
        JsonbSet(document, path, ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonbText?> JsonbReplace<T>(Field<JsonbText> document, string path, T value, SqlType<T> valueType) =>
        JsonbReplace(document, ExpressionOperand.Capture(path, SqlTypes.Text), ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonbText?> JsonbReplace<T>(Field<JsonbText> document, Field<string> path, T value, SqlType<T> valueType) =>
        JsonbReplace(document, path, ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonbText?> JsonbInsert<T>(Field<JsonbText> document, string path, T value, SqlType<T> valueType) =>
        JsonbInsert(document, ExpressionOperand.Capture(path, SqlTypes.Text), ExpressionOperand.Capture(value, valueType));

    /// <summary>Captures the typed replacement value at the document mutation call.</summary>
    public static Field<JsonbText?> JsonbInsert<T>(Field<JsonbText> document, Field<string> path, T value, SqlType<T> valueType) =>
        JsonbInsert(document, path, ExpressionOperand.Capture(value, valueType));

    /// <summary>Creates a single-member SQL/JSON object from a key and value.</summary>
    public static Field<JsonbText> JsonbObject<T>(Field<string> key, Field<T> value) =>
        JsonbObject(JsonEntry(key, value));

    /// <summary>Captures the name of a SQL/JSON object member.</summary>
    public static Field<JsonbText> JsonbObject<T>(string key, Field<T> value) =>
        JsonbObject(JsonEntry(key, value));

    /// <summary>Creates an object from the enumerated entries, freezing their order.</summary>
    public static Field<JsonbText> JsonbObject(IEnumerable<SqlJsonEntry> entries) =>
        JsonbObject(entries.ToArray());

    /// <summary>Creates an array from the enumerated fields, freezing their order.</summary>
    public static Field<JsonbText> JsonbArray(IEnumerable<IField> fields) =>
        JsonbArray(fields.ToArray());

    /// <summary>Aggregates a declared JSON member.</summary>
    public static Field<JsonbText?> JsonbObjectAgg<T>(SqlJsonEntry<T> member) =>
        JsonbObjectAgg(member.Key, member.Value);

    /// <summary>Aggregates a field using its declared SQL name.</summary>
    public static Field<JsonbText?> JsonbObjectAgg<T>(Field<T> value) =>
        JsonbObjectAgg(JsonEntry(value));

    /// <summary>Captures the name of the aggregated member.</summary>
    public static Field<JsonbText?> JsonbObjectAgg<T>(string key, Field<T> value) =>
        JsonbObjectAgg(ExpressionOperand.Capture(key, SqlTypes.Text), value);
}
