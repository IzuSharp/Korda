using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralJsonAccess
{
    internal static object? Apply(string name, object?[] args, IOperation at)
    {
        if (args is [var model]) return StructuralFieldDispatch.Visit(model, new Read(name, at), at);
        if (args is [var receiver, var input] && name.StartsWith("WithJsonGet", StringComparison.Ordinal))
            return StructuralFieldDispatch.Visit(receiver, new Update(name, input, at), at);
        return (name, args) switch
        {
            (nameof(Sql.JsonGetAttribute), [Field<JsonText> document, Field<string> key]) => Sql.JsonGetAttribute(document, key),
            (nameof(Sql.JsonGetAttribute), [Field<JsonText?> document, Field<string> key]) => Sql.JsonGetAttribute(document, key),
            (nameof(Sql.JsonGetAttributeAsText), [Field<JsonText> document, Field<string> key]) => Sql.JsonGetAttributeAsText(document, key),
            (nameof(Sql.JsonGetAttributeAsText), [Field<JsonText?> document, Field<string> key]) => Sql.JsonGetAttributeAsText(document, key),
            (nameof(Sql.JsonGetElement), [Field<JsonText> document, Field<int> index]) => Sql.JsonGetElement(document, index),
            (nameof(Sql.JsonGetElement), [Field<JsonText?> document, Field<int> index]) => Sql.JsonGetElement(document, index),
            (nameof(Sql.JsonGetElementAsText), [Field<JsonText> document, Field<int> index]) => Sql.JsonGetElementAsText(document, index),
            (nameof(Sql.JsonGetElementAsText), [Field<JsonText?> document, Field<int> index]) => Sql.JsonGetElementAsText(document, index),
            (nameof(Sql.JsonbGetAttribute), [Field<JsonbText> document, Field<string> key]) => Sql.JsonbGetAttribute(document, key),
            (nameof(Sql.JsonbGetAttribute), [Field<JsonbText?> document, Field<string> key]) => Sql.JsonbGetAttribute(document, key),
            (nameof(Sql.JsonbGetAttributeAsText), [Field<JsonbText> document, Field<string> key]) => Sql.JsonbGetAttributeAsText(document, key),
            (nameof(Sql.JsonbGetAttributeAsText), [Field<JsonbText?> document, Field<string> key]) => Sql.JsonbGetAttributeAsText(document, key),
            (nameof(Sql.JsonbGetElement), [Field<JsonbText> document, Field<int> index]) => Sql.JsonbGetElement(document, index),
            (nameof(Sql.JsonbGetElement), [Field<JsonbText?> document, Field<int> index]) => Sql.JsonbGetElement(document, index),
            (nameof(Sql.JsonbGetElementAsText), [Field<JsonbText> document, Field<int> index]) => Sql.JsonbGetElementAsText(document, index),
            (nameof(Sql.JsonbGetElementAsText), [Field<JsonbText?> document, Field<int> index]) => Sql.JsonbGetElementAsText(document, index),
            _ => throw Unknown(at)
        };
    }

    // A text-producing accessor has the same CLR result for JSON and JSONB. The
    // original document operation identifies which registered SQL arm was used.
    internal static string ReceiverKind(object? receiver, IOperation at) => receiver is IFieldPayload { Node: JsonConstructionNode json }
        ? json.Operation switch
        {
            FunctionId.JsonGetAttribute or FunctionId.JsonGetAttributeAsText or FunctionId.JsonGetElement or FunctionId.JsonGetElementAsText => "json",
            FunctionId.JsonbGetAttribute or FunctionId.JsonbGetAttributeAsText or FunctionId.JsonbGetElement or FunctionId.JsonbGetElementAsText => "jsonb",
            _ => throw Unknown(at)
        } : throw Unknown(at);

    private sealed class Read(string name, IOperation at) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> model) => name switch
        {
            nameof(JsonModelOperations.GetJsonGetAttributeField) => model.GetJsonGetAttributeField(),
            nameof(JsonModelOperations.GetJsonGetAttributeAttribute) => model.GetJsonGetAttributeAttribute(),
            nameof(JsonModelOperations.GetJsonGetAttributeAsTextField) => model.GetJsonGetAttributeAsTextField(),
            nameof(JsonModelOperations.GetJsonGetAttributeAsTextAttribute) => model.GetJsonGetAttributeAsTextAttribute(),
            nameof(JsonModelOperations.GetJsonGetElementField) => model.GetJsonGetElementField(),
            nameof(JsonModelOperations.GetJsonGetElementIndex) => model.GetJsonGetElementIndex(),
            nameof(JsonModelOperations.GetJsonGetElementAsTextField) => model.GetJsonGetElementAsTextField(),
            nameof(JsonModelOperations.GetJsonGetElementAsTextIndex) => model.GetJsonGetElementAsTextIndex(),
            _ => throw Unknown(at)
        };
    }

    private sealed class Update(string name, object? value, IOperation at) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> model) => StructuralFieldDispatch.Visit(value, new Replace<T>(name, model, at), at);
    }

    private sealed class Replace<T>(string name, Field<T> model, IOperation at) : IStructuralFieldOperation
    {
        public object? Run<TValue>(Field<TValue> value) => name switch
        {
            nameof(JsonModelOperations.WithJsonGetAttributeField) => model.WithJsonGetAttributeField(value),
            nameof(JsonModelOperations.WithJsonGetAttributeAttribute) => model.WithJsonGetAttributeAttribute(value),
            nameof(JsonModelOperations.WithJsonGetAttributeAsTextField) => model.WithJsonGetAttributeAsTextField(value),
            nameof(JsonModelOperations.WithJsonGetAttributeAsTextAttribute) => model.WithJsonGetAttributeAsTextAttribute(value),
            nameof(JsonModelOperations.WithJsonGetElementField) => model.WithJsonGetElementField(value),
            nameof(JsonModelOperations.WithJsonGetElementIndex) => model.WithJsonGetElementIndex(value),
            nameof(JsonModelOperations.WithJsonGetElementAsTextField) => model.WithJsonGetElementAsTextField(value),
            nameof(JsonModelOperations.WithJsonGetElementAsTextIndex) => model.WithJsonGetElementAsTextIndex(value),
            _ => throw Unknown(at)
        };
    }

    private static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The JSON access requires a closed document field and a typed key or index.");
}
