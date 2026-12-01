using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static class StructuralJsonChange
{
    internal static string Kind(IField receiver, IOperation input) => QueryProjection.Payload(receiver).Node switch
    {
        JsonConstructionNode { Operation: FunctionId.JsonKeys or FunctionId.JsonInsert or FunctionId.JsonRemove or FunctionId.JsonReplace or FunctionId.JsonSet } => "json",
        JsonConstructionNode { Operation: FunctionId.JsonbKeys or FunctionId.JsonbInsert or FunctionId.JsonbRemove or FunctionId.JsonbReplace or FunctionId.JsonbSet } => "jsonb",
        _ => throw Unknown(input)
    };

    internal static object? Apply(string name, object?[] arguments, IOperation input) => (name, arguments) switch
    {
        (nameof(Sql.JsonKeys), [Field<JsonText> doc]) => Sql.JsonKeys(doc),
        (nameof(Sql.JsonRemove), [Field<JsonText> doc, Field<string> path]) => Sql.JsonRemove(doc, path),
        (nameof(Sql.JsonKeys), [Field<JsonText?> doc]) => Sql.JsonKeys(doc),
        (nameof(Sql.JsonRemove), [Field<JsonText?> doc, Field<string> path]) => Sql.JsonRemove(doc, path),
        (nameof(Sql.JsonbKeys), [Field<JsonbText> doc]) => Sql.JsonbKeys(doc),
        (nameof(Sql.JsonbRemove), [Field<JsonbText> doc, Field<string> path]) => Sql.JsonbRemove(doc, path),
        (nameof(Sql.JsonbKeys), [Field<JsonbText?> doc]) => Sql.JsonbKeys(doc),
        (nameof(Sql.JsonbRemove), [Field<JsonbText?> doc, Field<string> path]) => Sql.JsonbRemove(doc, path),
        (_, [IField doc, Field<string> path, IField value]) => StructuralFieldDispatch.Visit(value, new Modify(name, doc, path, input), input),
        (_, [IField model, IField replacement]) => StructuralFieldDispatch.Visit(model, new ChangeModel(name, replacement, input), input),
        (_, [IField model]) => StructuralFieldDispatch.Visit(model, new ReadModel(name, input), input),
        _ => throw Unknown(input)
    };

    private sealed record Modify(string Name, IField Source, Field<string> Path, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> value) => (Name, Source) switch
        {
            (nameof(Sql.JsonInsert), Field<JsonText> doc) => Sql.JsonInsert(doc, Path, value),
            (nameof(Sql.JsonInsert), Field<JsonText?> doc) => Sql.JsonInsert(doc, Path, value),
            (nameof(Sql.JsonReplace), Field<JsonText> doc) => Sql.JsonReplace(doc, Path, value),
            (nameof(Sql.JsonReplace), Field<JsonText?> doc) => Sql.JsonReplace(doc, Path, value),
            (nameof(Sql.JsonSet), Field<JsonText> doc) => Sql.JsonSet(doc, Path, value),
            (nameof(Sql.JsonSet), Field<JsonText?> doc) => Sql.JsonSet(doc, Path, value),
            (nameof(Sql.JsonbInsert), Field<JsonbText> doc) => Sql.JsonbInsert(doc, Path, value),
            (nameof(Sql.JsonbInsert), Field<JsonbText?> doc) => Sql.JsonbInsert(doc, Path, value),
            (nameof(Sql.JsonbReplace), Field<JsonbText> doc) => Sql.JsonbReplace(doc, Path, value),
            (nameof(Sql.JsonbReplace), Field<JsonbText?> doc) => Sql.JsonbReplace(doc, Path, value),
            (nameof(Sql.JsonbSet), Field<JsonbText> doc) => Sql.JsonbSet(doc, Path, value),
            (nameof(Sql.JsonbSet), Field<JsonbText?> doc) => Sql.JsonbSet(doc, Path, value),
            _ => throw Unknown(At)
        };
    }

    private sealed record ReadModel(string Name, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> model) => Name switch
        {
            nameof(JsonModelOperations.GetJsonInsertField) => model.GetJsonInsertField(),
            nameof(JsonModelOperations.GetJsonInsertPath) => model.GetJsonInsertPath(),
            nameof(JsonModelOperations.GetJsonInsertValue) => model.GetJsonInsertValue(),
            nameof(JsonModelOperations.GetJsonSetField) => model.GetJsonSetField(),
            nameof(JsonModelOperations.GetJsonSetPath) => model.GetJsonSetPath(),
            nameof(JsonModelOperations.GetJsonSetValue) => model.GetJsonSetValue(),
            nameof(JsonModelOperations.GetJsonReplaceField) => model.GetJsonReplaceField(),
            nameof(JsonModelOperations.GetJsonReplacePath) => model.GetJsonReplacePath(),
            nameof(JsonModelOperations.GetJsonReplaceValue) => model.GetJsonReplaceValue(),
            nameof(JsonModelOperations.GetJsonRemoveField) => model.GetJsonRemoveField(),
            nameof(JsonModelOperations.GetJsonRemovePath) => model.GetJsonRemovePath(),
            nameof(JsonModelOperations.GetJsonKeysField) => model.GetJsonKeysField(),
            _ => throw Unknown(At)
        };
    }

    private sealed record ChangeModel(string Name, IField Value, IOperation At) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> model) =>
            StructuralFieldDispatch.Visit(Value, new Replace<T>(Name, model, At), At);
    }

    private sealed record Replace<T>(string Name, Field<T> Model, IOperation At) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> value) => Name switch
        {
            nameof(JsonModelOperations.WithJsonInsertField) => Model.WithJsonInsertField(value),
            nameof(JsonModelOperations.WithJsonInsertPath) => Model.WithJsonInsertPath(value),
            nameof(JsonModelOperations.WithJsonInsertValue) => Model.WithJsonInsertValue(value),
            nameof(JsonModelOperations.WithJsonSetField) => Model.WithJsonSetField(value),
            nameof(JsonModelOperations.WithJsonSetPath) => Model.WithJsonSetPath(value),
            nameof(JsonModelOperations.WithJsonSetValue) => Model.WithJsonSetValue(value),
            nameof(JsonModelOperations.WithJsonReplaceField) => Model.WithJsonReplaceField(value),
            nameof(JsonModelOperations.WithJsonReplacePath) => Model.WithJsonReplacePath(value),
            nameof(JsonModelOperations.WithJsonReplaceValue) => Model.WithJsonReplaceValue(value),
            nameof(JsonModelOperations.WithJsonRemoveField) => Model.WithJsonRemoveField(value),
            nameof(JsonModelOperations.WithJsonRemovePath) => Model.WithJsonRemovePath(value),
            nameof(JsonModelOperations.WithJsonKeysField) => Model.WithJsonKeysField(value),
            _ => throw Unknown(At)
        };
    }

    private static StructuralSqlOperand.Unproved Unknown(IOperation input) =>
        new(input, "ORMPC004", "The JSON operation requires a known document, path and typed value.");
}
