using System.Globalization;

namespace Korda.Orm;

internal readonly record struct JsonIntegerTarget(string Store, string Minimum, string Maximum)
{
    // Both dialects convert to a wide integer before applying the requested bounds and ON ERROR policy.
    internal static JsonIntegerTarget? For(SqlTypeDescriptor? type) =>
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

    internal static JsonIntegerTarget? ForMariaDb(SqlTypeDescriptor? type) =>
        type == SqlTypes.NullableInt64.Descriptor ? new("SIGNED", "-9223372036854775808", "9223372036854775807") :
        type == SqlTypes.NullableUInt64.Descriptor ? new("UNSIGNED", "0", "18446744073709551615") : For(type);

    internal static string? FixedValue(DocumentOutcome outcome, string store) => (store, outcome.DefaultValue) switch
    {
        ("SIGNED", LiteralNode { Value: TypedLiteral.IntegerValue integer }) => integer.Value.ToString(CultureInfo.InvariantCulture),
        ("UNSIGNED", LiteralNode { Value: TypedLiteral.UnsignedValue integer }) => integer.Value.ToString(CultureInfo.InvariantCulture),
        _ => null
    };
}
