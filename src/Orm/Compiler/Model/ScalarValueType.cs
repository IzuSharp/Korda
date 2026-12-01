using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Model;

// The compiler knows these provider-independent scalar capture contracts without loading application types.
internal sealed record ScalarValueType(SpecialType Carrier, string Keyword, string Member, SqlTypeDescriptor Descriptor)
{
    private static readonly ScalarValueType[] Types =
    [
        new(SpecialType.System_SByte, "sbyte", nameof(SqlTypes.Int8), SqlTypes.Int8.Descriptor),
        new(SpecialType.System_Byte, "byte", nameof(SqlTypes.UInt8), SqlTypes.UInt8.Descriptor),
        new(SpecialType.System_Int16, "short", nameof(SqlTypes.Int16), SqlTypes.Int16.Descriptor),
        new(SpecialType.System_UInt16, "ushort", nameof(SqlTypes.UInt16), SqlTypes.UInt16.Descriptor),
        new(SpecialType.System_UInt32, "uint", nameof(SqlTypes.UInt32), SqlTypes.UInt32.Descriptor),
        new(SpecialType.System_Int32, "int", nameof(SqlTypes.Int32), SqlTypes.Int32.Descriptor),
        new(SpecialType.System_Int64, "long", nameof(SqlTypes.Int64), SqlTypes.Int64.Descriptor),
        new(SpecialType.System_Boolean, "bool", nameof(SqlTypes.Boolean), SqlTypes.Boolean.Descriptor),
        new(SpecialType.System_String, "string", nameof(SqlTypes.Text), SqlTypes.Text.Descriptor),
        new(SpecialType.System_Double, "double", nameof(SqlTypes.Float64), SqlTypes.Float64.Descriptor),
        new(SpecialType.System_Decimal, "decimal", nameof(SqlTypes.Decimal), SqlTypes.Decimal.Descriptor)
    ];

    internal static bool UsesInferredText(MethodBinding binding, IMethodSymbol method) =>
        binding.OperationId is "atom.a02.value" or "atom.a02.literal" &&
        method is { Parameters.Length: 1, TypeArguments: [{ SpecialType: SpecialType.System_String }] };

    internal static ScalarValueType? Find(SpecialType type) => Array.Find(Types, entry => entry.Carrier == type);
    internal static ScalarValueType Of(SqlTypeDescriptor descriptor) =>
        Array.Find(Types, entry => entry.Descriptor.ClrIdentity == descriptor.ClrIdentity) ??
        throw new InvalidOperationException("Unsupported portable scalar capture type.");
}
