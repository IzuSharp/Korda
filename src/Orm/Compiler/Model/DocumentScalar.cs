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

    internal static bool IsDocument(ScalarValueType type) => type.Descriptor.Id.Value is "json" or "pg.jsonb";

    internal static ScalarValueType? Field(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeArguments: [var carrier] } ? Find(carrier) : null;
}
