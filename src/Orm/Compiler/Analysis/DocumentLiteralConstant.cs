using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class DocumentLiteralConstant
{
    internal static Optional<object?> Read(IOperation value, KnownMethodMatcher matcher, int maxBytes, out MethodBinding? used, out string? diagnostic)
    {
        used = null;
        diagnostic = null;
        if (value is IConversionOperation { OperatorMethod: null, Type: INamedTypeSymbol nullable } conversion &&
            nullable.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], conversion.Operand.Type)) value = conversion.Operand;
        if (value.ConstantValue is { HasValue: true, Value: null }) return new(null);
        if (value is not IInvocationOperation { TargetMethod: { IsStatic: true, Parameters: [{ Type.SpecialType: SpecialType.System_String }] } method,
                Arguments: [var source] } || source.Value.ConstantValue is not { HasValue: true } constant ||
            constant.Value is not (string or null)) return default;
        string? text = (string?)constant.Value;
        if (text is not null && System.Text.Encoding.UTF8.GetByteCount(text) > maxBytes)
        {
            diagnostic = "ORMPC010";
            return default;
        }
        var owner = method.ContainingType;
        string identity = owner.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        bool parser = method.Name == "Parse" && owner.ContainingAssembly.Identity.GetDisplayName() == typeof(JsonText).Assembly.FullName &&
            identity is "global::Korda.Orm.JsonText" or "global::Korda.Orm.JsonbText";
        if (!parser)
        {
            string? expected = (identity, method.Name) switch
            {
                ("global::Korda.Orm.Sql", "Json" or "JsonOrNull") => "document.json-data",
                ("global::Korda.Orm.Sql", "Jsonb" or "JsonbOrNull") => "document.jsonb-data",
                ("global::Korda.Orm.SqlXml", "ValueOf" or "OrNull") => "document.xml-lexical",
                _ => null
            };
            if (expected is null) return default;
            (used, diagnostic) = matcher.Match(method);
            if (used?.OperationId != expected || used.ReplayRecipeId is null)
            {
                diagnostic ??= "ORMPC026";
                return default;
            }
        }
        try
        {
            return (identity, method.Name) switch
            {
                ("global::Korda.Orm.JsonText", "Parse") when text is not null => new(JsonText.Parse(text)),
                ("global::Korda.Orm.JsonbText", "Parse") when text is not null => new(JsonbText.Parse(text)),
                ("global::Korda.Orm.Sql", "Json") => new(Sql.Json(text)),
                ("global::Korda.Orm.Sql", "JsonOrNull") => new(Sql.JsonOrNull(text)),
                ("global::Korda.Orm.Sql", "Jsonb") => new(Sql.Jsonb(text)),
                ("global::Korda.Orm.Sql", "JsonbOrNull") => new(Sql.JsonbOrNull(text)),
                ("global::Korda.Orm.SqlXml", "ValueOf") => new(SqlXml.ValueOf(text)),
                ("global::Korda.Orm.SqlXml", "OrNull") => new(SqlXml.OrNull(text)),
                _ => default
            };
        }
        catch (KordaOrmException)
        {
            diagnostic = "ORMPC008";
            return default;
        }
    }

    internal static bool Same(object? original, object? frozen) => (original, frozen) switch
    {
        (JsonText a, JsonText b) => a.ToString() == b.ToString(),
        (JsonbText a, JsonbText b) => a.ToString() == b.ToString(),
        _ => Equals(original, frozen)
    };
}
