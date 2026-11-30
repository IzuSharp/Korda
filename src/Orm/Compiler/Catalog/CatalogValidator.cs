using System.Text.Json;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Catalog;

internal static class CatalogValidator
{
    internal static KordaOrmException Invalid(string detail) => new("ORMPC026", "MethodBindingCatalog", detail);

    internal static void Keys(JsonElement obj, params string[] names)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.EnumerateObject().Select(p => p.Name).SequenceEqual(names))
            throw Invalid("Invalid catalogue property set or order.");
    }

    internal static string Text(JsonElement element)
        => element.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(element.GetString())
        ? element.GetString()! : throw Invalid("Expected a non-empty catalogue identifier.");

    internal static T EnumValue<T>(JsonElement element) where T : struct, Enum
        => Enum.TryParse<T>(Text(element), out var parsed) && parsed.ToString() == Text(element) &&
           Enum.IsDefined(parsed) ? parsed : throw Invalid($"Invalid {typeof(T).Name}.");

    internal static ArgumentBinding Role(JsonElement row, int ordinal)
    {
        Keys(row, "ParameterOrdinal", "Role", "Minimum", "Maximum", "StaticDomain");
        var role = EnumValue<ArgumentRole>(row.GetProperty("Role"));
        var minimum = row.GetProperty("Minimum").GetInt32();
        int? maximum = row.GetProperty("Maximum") is { ValueKind: JsonValueKind.Null } ? null : row.GetProperty("Maximum").GetInt32();
        StaticValueDomainId? domain = row.GetProperty("StaticDomain") is { ValueKind: JsonValueKind.Null } ? null :
            new StaticValueDomainId(Text(row.GetProperty("StaticDomain")));
        if (row.GetProperty("ParameterOrdinal").GetInt32() != ordinal || minimum < 0 || maximum < minimum ||
            (role == ArgumentRole.StructuralConstant && domain is null))
            throw Invalid($"Invalid role or cardinality for parameter {ordinal}.");
        return new(ordinal, role, new(minimum, maximum), domain);
    }
}
