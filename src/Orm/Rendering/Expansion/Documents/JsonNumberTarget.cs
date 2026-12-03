using System.Globalization;

namespace Korda.Orm;

internal readonly record struct JsonNumberTarget(string Store, string Minimum, string Maximum, int Precision = 20, int Scale = 0)
{
    internal const string MaximumSingle = "3.4028234663852886e38";

    private static readonly Dictionary<SqlTypeDescriptor, SqlTypeDescriptor> RequiredNumbers = new()
    {
        [SqlTypes.Int8.Descriptor] = SqlTypes.NullableInt8.Descriptor,
        [SqlTypes.UInt8.Descriptor] = SqlTypes.NullableUInt8.Descriptor,
        [SqlTypes.Int16.Descriptor] = SqlTypes.NullableInt16.Descriptor,
        [SqlTypes.UInt16.Descriptor] = SqlTypes.NullableUInt16.Descriptor,
        [SqlTypes.Int32.Descriptor] = SqlTypes.NullableInt32.Descriptor,
        [SqlTypes.UInt32.Descriptor] = SqlTypes.NullableUInt32.Descriptor,
        [SqlTypes.Int64.Descriptor] = SqlTypes.NullableInt64.Descriptor,
        [SqlTypes.UInt64.Descriptor] = SqlTypes.NullableUInt64.Descriptor,
        [SqlTypes.Float32.Descriptor] = SqlTypes.NullableFloat32.Descriptor,
        [SqlTypes.Float64.Descriptor] = SqlTypes.NullableFloat64.Descriptor
    };

    // The JSON extraction and its exceptional outcomes can return SQL NULL.
    // Only the physical expression uses the nullable form. The requested logical
    // type stays on the original projection and its ordinary or compiled reader.
    internal static JsonConstructionNode RequiredWire(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { Nullability: SqlNullability.NonNull } required || OptionalNumber(required) is not { } optional)
            return node;
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-value.required-number",
                "document.mysql-family.required-number", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        return node with { Returning = optional, ResultType = optional };
    }

    internal static SqlTypeDescriptor? OptionalNumber(SqlTypeDescriptor required)
    {
        if (RequiredNumbers.TryGetValue(required, out var optional)) return optional;
        if (required.Id.Value != "decimal" || required != (SqlTypes.Decimal.Descriptor with { Facets = required.Facets }))
            return null;
        optional = SqlTypes.NullableDecimal.Descriptor with { Facets = required.Facets };
        return FacetedDecimal(optional) is null ? null : optional;
    }

    internal string? WideDecimal => Store.StartsWith("DECIMAL(", StringComparison.Ordinal)
        ? FormattableString.Invariant($"DECIMAL(65,{Scale})") : null;

    // Both dialects convert to a wide integer before applying the requested bounds and ON ERROR policy.
    internal static JsonNumberTarget? NarrowInteger(SqlTypeDescriptor? type) =>
        type?.Id.Value switch
        {
            "int8" when type == SqlTypes.NullableInt8.Descriptor => new("SIGNED", "-128", "127"),
            "uint8" when type == SqlTypes.NullableUInt8.Descriptor => new("UNSIGNED", "0", "255"),
            "int16" when type == SqlTypes.NullableInt16.Descriptor => new("SIGNED", "-32768", "32767"),
            "uint16" when type == SqlTypes.NullableUInt16.Descriptor => new("UNSIGNED", "0", "65535"),
            "int32" when type == SqlTypes.NullableInt32.Descriptor => new("SIGNED", "-2147483648", "2147483647"),
            "uint32" when type == SqlTypes.NullableUInt32.Descriptor => new("UNSIGNED", "0", "4294967295"),
            _ => null
        };

    internal static JsonNumberTarget? ForReturnType(SqlTypeDescriptor type)
    {
        if (type == SqlTypes.NullableFloat64.Descriptor) return new("DOUBLE", "-1.7976931348623157e308", "1.7976931348623157e308");
        if (type == SqlTypes.NullableFloat32.Descriptor) return new("DOUBLE", "-" + MaximumSingle, MaximumSingle);
        if (type == SqlTypes.NullableInt64.Descriptor) return new("SIGNED", "-9223372036854775808", "9223372036854775807");
        if (type == SqlTypes.NullableUInt64.Descriptor) return new("UNSIGNED", "0", "18446744073709551615");
        return type.Id.Value == "decimal" ? FacetedDecimal(type) : NarrowInteger(type);
    }

    internal static JsonNumberTarget? FacetedDecimal(SqlTypeDescriptor? type)
    {
        if (type?.Facets is not { Precision: int precision, Scale: int scale, Domain: null, Length: null, ElementType: null } facets ||
            precision is < 1 or > 28 || scale < 0 || scale > precision ||
            type != (SqlTypes.NullableDecimal.Descriptor with { Facets = facets })) return null;

        string whole = precision == scale ? "0" : new string('9', precision - scale);
        string maximum = scale == 0 ? whole : whole + "." + new string('9', scale);
        return new(FormattableString.Invariant($"DECIMAL({precision},{scale})"), "-" + maximum, maximum, precision, scale);
    }

    internal static string? FixedValue(DocumentOutcome outcome, string store) => (store, outcome.DefaultValue) switch
    {
        ("SIGNED", LiteralNode { Value: TypedLiteral.IntegerValue integer }) => integer.Value.ToString(CultureInfo.InvariantCulture),
        ("UNSIGNED", LiteralNode { Value: TypedLiteral.UnsignedValue integer }) => integer.Value.ToString(CultureInfo.InvariantCulture),
        ("DOUBLE", LiteralNode { Value: TypedLiteral.DoubleValue value }) when double.IsFinite(value.Value) =>
            value.Value.ToString("R", CultureInfo.InvariantCulture),
        ("DOUBLE", LiteralNode { Value: TypedLiteral.FloatValue value }) when float.IsFinite(value.Value) =>
            ((double)value.Value).ToString("R", CultureInfo.InvariantCulture),
        (_, LiteralNode { Value: TypedLiteral.DecimalValue number }) when store.StartsWith("DECIMAL(", StringComparison.Ordinal) =>
            number.Value.ToString(CultureInfo.InvariantCulture),
        _ => null
    };
}
