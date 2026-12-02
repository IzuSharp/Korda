using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Model;

internal static class DocumentScalar
{
    internal static readonly ScalarValueType[] Carriers =
    [
        new(SpecialType.None, "global::Korda.Orm.JsonText", nameof(Sql.JsonType), Sql.JsonType.Descriptor),
        new(SpecialType.None, "global::Korda.Orm.JsonText?", nameof(Sql.NullableJsonType), Sql.NullableJsonType.Descriptor),
        new(SpecialType.None, "global::Korda.Orm.JsonbText", nameof(Sql.JsonbType), Sql.JsonbType.Descriptor),
        new(SpecialType.None, "global::Korda.Orm.JsonbText?", nameof(Sql.NullableJsonbType), Sql.NullableJsonbType.Descriptor)
    ];

    internal static ScalarValueType? Find(ITypeSymbol? type)
    {
        if (type is null) return null;
        bool nullable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        var carrier = nullable ? ((INamedTypeSymbol)type).TypeArguments[0] : type;
        if (carrier.Name is not (nameof(JsonText) or nameof(JsonbText)) ||
            carrier.ContainingAssembly.Identity.GetDisplayName() != typeof(JsonText).Assembly.FullName) return null;
        string keyword = carrier.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + (nullable ? "?" : "");
        return Array.Find(Carriers, c => c.Keyword == keyword);
    }

    internal static FunctionId? Function(string? operation) => operation switch
    {
        "document.json-value" => FunctionId.JsonValue,
        "document.json-query" => FunctionId.JsonQuery,
        "document.jsonb-query" => FunctionId.JsonbQuery,
        "document.jsonb-value" => FunctionId.JsonbValue,
        "document.json-array-length" => FunctionId.JsonArrayLength,
        "document.jsonb-array-length" => FunctionId.JsonbArrayLength,
        "document.json-exists" => FunctionId.JsonExists,
        "document.jsonb-exists" => FunctionId.JsonbExists,
        "document.json-key-exists" => FunctionId.JsonKeyExists,
        "document.jsonb-key-exists" => FunctionId.JsonbKeyExists,
        _ => null
    };

    internal static bool HasOperandRoutes(MethodBinding binding) => binding.ReceiverOperations.Length == 2 &&
        binding.ReceiverOperations[0].OperationId is
            "model.e13.isjson.read-field" or "model.e13.isjson.replace-field" or
            "model.e13.jsonarraylength.read-field" or "model.e13.jsonarraylength.replace-field" or
            "model.e13.jsonkeyexists.read-json" or "model.e13.jsonkeyexists.replace-json" or
            "model.e13.jsonkeyexists.read-key" or "model.e13.jsonkeyexists.replace-key";

    internal static bool ModelRead(string? operation) => operation is
        "model.e13.jsonbarraylength.read-field" or "model.e13.jsonbkeyexists.read-json" or "model.e13.jsonbkeyexists.read-key" or
        "model.e13.jsonarraylength.read-field" or "model.e13.jsonkeyexists.read-json" or "model.e13.jsonkeyexists.read-key" or
        "model.e13.jsonvalue.read-json" or "model.e13.jsonvalue.read-path" or
        "model.e13.jsonvalue.read-onemptydefault" or "model.e13.jsonvalue.read-onerrordefault";

    internal static bool ModelReplace(string? operation) => operation is
        "model.e13.jsonbarraylength.replace-field" or "model.e13.jsonbkeyexists.replace-json" or "model.e13.jsonbkeyexists.replace-key" or
        "model.e13.jsonarraylength.replace-field" or "model.e13.jsonkeyexists.replace-json" or "model.e13.jsonkeyexists.replace-key" or
        "model.e13.jsonvalue.replace-json" or "model.e13.jsonvalue.replace-path" || OptionalDefault(operation);

    internal static bool OptionalDefault(string? operation) => operation is
        "model.e13.jsonvalue.replace-onemptydefault" or "model.e13.jsonvalue.replace-onerrordefault";

    internal static bool IsDocument(ScalarValueType type) => type.Descriptor.Id.Value is "json" or "pg.jsonb";

    internal static ScalarValueType? Field(ITypeSymbol? type) =>
        type is INamedTypeSymbol { Name: "Field", Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts",
            TypeArguments: [var carrier] } ? Find(carrier) : null;
}

internal sealed record DocumentOption(ScalarValueType Source, string? TargetMember, string? ReceiverOperation = null)
{
    internal static bool DefaultStep(IMethodSymbol method) => method is
        { IsStatic: false, Parameters.Length: 0, ContainingType: { Name: nameof(JsonValueDefaultStep<int>), Arity: 1 } } &&
        method.Name is nameof(JsonValueDefaultStep<int>.OnEmpty) or nameof(JsonValueDefaultStep<int>.OnError);

    internal static bool StartsDefault(IMethodSymbol method) => method.Name == nameof(Sql.Default) &&
        method.ReturnType is INamedTypeSymbol { Name: nameof(JsonValueDefaultStep<int>), Arity: 1 };

    internal static bool Matches(string? operation) => operation is "document.returning" or
        "document.null-on-empty" or "document.error-on-empty" or "document.default-on-empty" or
        "document.null-on-error" or "document.error-on-error" or "document.default-on-error";
}
