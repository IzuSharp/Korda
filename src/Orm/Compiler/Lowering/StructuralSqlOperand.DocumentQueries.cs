using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadJsonQuery(IOperation input, out object? result)
    {
        result = null;
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding ||
            binding.ResultRuleId is not ("document.closed-query" or "document.closed-change" or "document.nullable-value") &&
            !DocumentScalar.HasOperandRoutes(binding) && binding.OperationId is not ("document.is-json" or "document.is-not-json" or "model.e13.jsonvalue.read-json" or "model.e13.jsonvalue.read-path" or
                "model.e13.jsonvalue.replace-json" or "model.e13.jsonvalue.replace-path" or
                "model.e13.jsonarraylength.read-field" or "model.e13.jsonarraylength.replace-field" or
                "model.e13.jsonkeyexists.read-json" or "model.e13.jsonkeyexists.replace-json" or
                "model.e13.jsonkeyexists.read-key" or "model.e13.jsonkeyexists.replace-key" or
                "document.json-array-length" or "document.jsonb-array-length" or "document.json-key-exists" or "document.jsonb-key-exists") ||
            binding.ReplayRecipeId != binding.SemanticRecipeId ||
            binding.ReplayRecipeId != $"Korda.Orm.{call.TargetMethod.ContainingType.MetadataName}.{call.TargetMethod.Name}") return false;
        if (binding.ResultRuleId == "document.nullable-value" &&
            (call.TargetMethod.Name is not (nameof(Sql.JsonValue) or nameof(Sql.JsonbValue)) ||
             binding.ParameterRoles.Any(parameter => parameter.Role != ArgumentRole.SqlChild))) return false;
        if (binding.ParameterRoles.Any(parameter => parameter.Role == ArgumentRole.RuntimeValue)) return false;
        var args = new object?[call.TargetMethod.Parameters.Length];
        bool hasPath = binding.OperationId is "document.json-value" or "document.json-query" or
            "document.jsonb-value" or "document.jsonb-query";
        foreach (var argument in call.Arguments)
        {
            var parameter = argument.Parameter!;
            args[parameter.Ordinal] = hasPath && (parameter.Ordinal == 1 || argument.Value is ILocalReferenceOperation)
                ? ReadDocumentField(argument.Value, parameter.Type) : Read(argument.Value, parameter.Type);
        }
        bool change = binding.ResultRuleId == "document.closed-change";
        result = change ? StructuralJsonChange.Apply(call.TargetMethod.Name, args, input) : ReadJsonQuery(call.TargetMethod.Name, args, input);
        if (DocumentScalar.HasOperandRoutes(binding))
        {
            var node = args[0] switch { Condition c => c.Node, IField f => QueryProjection.Payload(f).Node, _ => null };
            var family = node switch
            {
                JsonConstructionNode { Operation: FunctionId.JsonArrayLength or FunctionId.JsonKeyExists } => "json",
                JsonConstructionNode { Operation: FunctionId.JsonbArrayLength or FunctionId.JsonbKeyExists } => "jsonb",
                PredicateNode { Operation: PredicateOperation.IsJson } => "isjson",
                NotNode { Expression: PredicateNode { Operation: PredicateOperation.IsJson } } => "isnotjson",
                _ => throw new Unproved(input, "ORMPC008", "The receiver does not expose the requested JSON operand.")
            };
            RecordReceiverOperation(binding, input, family);
        }
        else if (!binding.ReceiverOperations.IsEmpty && args[0] is IField receiver)
        {
            var family = change ? StructuralJsonChange.Kind(receiver, input) : QueryProjection.Payload(receiver).Node switch
            {
                JsonConstructionNode { Operation: FunctionId.JsonQuery } => "json",
                JsonConstructionNode { Operation: FunctionId.JsonbQuery } => "jsonb",
                _ => throw new Unproved(input, "ORMPC004", "A wrapper requires a proved JSON query expression.")
            };
            RecordReceiverOperation(binding, input, family);
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private static object? ReadJsonQuery(string name, object?[] args, IOperation input) => (name, args) switch
    {
        (nameof(Sql.IsJson) or nameof(Sql.IsNotJson), [IField field]) =>
            StructuralFieldDispatch.Visit(field, new DocumentPredicate(name, null), input),
        (nameof(JsonModelOperations.GetIsJsonField), [Condition model]) => model.GetIsJsonField(),
        (nameof(JsonModelOperations.WithIsJsonField), [Condition model, IField field]) =>
            StructuralFieldDispatch.Visit(field, new DocumentPredicate(name, model), input),
        (nameof(Sql.JsonArrayLength), [Field<JsonText> value]) => Sql.JsonArrayLength(value),
        (nameof(Sql.JsonArrayLength), [Field<JsonText?> value]) => Sql.JsonArrayLength(value),
        (nameof(Sql.JsonbArrayLength), [Field<JsonbText> value]) => Sql.JsonbArrayLength(value),
        (nameof(Sql.JsonbArrayLength), [Field<JsonbText?> value]) => Sql.JsonbArrayLength(value),
        (nameof(Sql.JsonKeyExists), [Field<JsonText> value, Field<string> key]) => Sql.JsonKeyExists(value, key),
        (nameof(Sql.JsonKeyExists), [Field<JsonText?> value, Field<string> key]) => Sql.JsonKeyExists(value, key),
        (nameof(Sql.JsonbKeyExists), [Field<JsonbText> value, Field<string> key]) => Sql.JsonbKeyExists(value, key),
        (nameof(Sql.JsonbKeyExists), [Field<JsonbText?> value, Field<string> key]) => Sql.JsonbKeyExists(value, key),
        (nameof(JsonModelOperations.GetJsonKeyExistsJson), [Condition model]) => model.GetJsonKeyExistsJson(),
        (nameof(JsonModelOperations.GetJsonKeyExistsKey), [Condition model]) => model.GetJsonKeyExistsKey(),
        (nameof(JsonModelOperations.WithJsonKeyExistsJson) or nameof(JsonModelOperations.WithJsonKeyExistsKey), [Condition model, IField field]) =>
            StructuralFieldDispatch.Visit(field, new KeyReplacement(name, model), input),
        (nameof(Sql.JsonValue), [Field<JsonText> value, Field<string> path]) => Sql.JsonValue(value, path),
        (nameof(Sql.JsonValue), [Field<JsonText?> value, Field<string> path]) => Sql.JsonValue(value, path),
        (nameof(Sql.JsonbValue), [Field<JsonbText> value, Field<string> path]) => Sql.JsonbValue(value, path),
        (nameof(Sql.JsonbValue), [Field<JsonbText?> value, Field<string> path]) => Sql.JsonbValue(value, path),
        (nameof(Sql.JsonQuery), [Field<JsonText> value, Field<string> path]) => Sql.JsonQuery(value, path),
        (nameof(Sql.JsonQuery), [Field<JsonText?> value, Field<string> path]) => Sql.JsonQuery(value, path),
        (nameof(Sql.JsonbQuery), [Field<JsonbText> value, Field<string> path]) => Sql.JsonbQuery(value, path),
        (nameof(Sql.JsonbQuery), [Field<JsonbText?> value, Field<string> path]) => Sql.JsonbQuery(value, path),
        (_, [IField model, ..]) => StructuralFieldDispatch.Visit(model, new JsonQueryModel(name, args, input), input),
        _ => throw new Unproved(input, "ORMPC004", "The JSON query requires closed document and path fields.")
    };

    private sealed record JsonQueryModel(string Name, object?[] Arguments, IOperation At) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> model) => Name switch
        {
            nameof(Sql.WithoutWrapper) => model.WithoutWrapper(),
            nameof(Sql.WithConditionalWrapper) => model.WithConditionalWrapper(),
            nameof(Sql.WithUnconditionalWrapper) => model.WithUnconditionalWrapper(),
            nameof(JsonModelOperations.GetJsonArrayLengthField) => model.GetJsonArrayLengthField(),
            nameof(JsonModelOperations.GetJsonValueJson) => model.GetJsonValueJson(),
            nameof(JsonModelOperations.GetJsonValuePath) => model.GetJsonValuePath(),
            nameof(JsonModelOperations.GetJsonQueryJson) => model.GetJsonQueryJson(),
            nameof(JsonModelOperations.GetJsonQueryPath) => model.GetJsonQueryPath(),
            nameof(JsonModelOperations.WithJsonQueryJson) or nameof(JsonModelOperations.WithJsonQueryPath) or
            nameof(JsonModelOperations.WithJsonValueJson) or nameof(JsonModelOperations.WithJsonValuePath) or
            nameof(JsonModelOperations.WithJsonArrayLengthField) =>
                StructuralFieldDispatch.Visit(Arguments[1], new QueryReplacement<T>(Name, model), At),
            _ => throw new Unproved(At, "ORMPC004", "Unknown JSON query model operation.")
        };
    }

    private sealed record QueryReplacement<T>(string Name, Field<T> Source) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> field) => Name switch
        {
            nameof(JsonModelOperations.WithJsonQueryJson) => Source.WithJsonQueryJson(field),
            nameof(JsonModelOperations.WithJsonQueryPath) => Source.WithJsonQueryPath(field),
            nameof(JsonModelOperations.WithJsonValueJson) => Source.WithJsonValueJson(field),
            nameof(JsonModelOperations.WithJsonValuePath) => Source.WithJsonValuePath(field),
            _ => Source.WithJsonArrayLengthField(field)
        };
    }

    private sealed record DocumentPredicate(string Method, Condition? Source) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Source is not null
            ? Source.WithIsJsonField(field)
            : Method == nameof(Sql.IsNotJson) ? field.IsNotJson() : field.IsJson();
    }

    private sealed record KeyReplacement(string Name, Condition Source) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Name == nameof(JsonModelOperations.WithJsonKeyExistsKey)
            ? Source.WithJsonKeyExistsKey(field) : Source.WithJsonKeyExistsJson(field);
    }
}
