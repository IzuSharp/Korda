using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Korda.Orm;

internal enum ScalarType { Float64, Int32, Text, Binary, Date, Uuid }
internal sealed record ScalarFunctionSignature(ScalarType Result, ImmutableArray<ScalarType> Inputs,
    int MinimumArguments, bool MayReturnNull, SqlVolatility Volatility);

internal static class ScalarFunctions
{
    // The closed table is also used by the portable compiler construction and volatility passes.
    private static readonly FrozenDictionary<FunctionId, ScalarFunctionSignature> Signatures = new Dictionary<FunctionId, ScalarFunctionSignature>
    {
        [FunctionId.Acos] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Asin] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Atan] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Acosh] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Asinh] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Atanh] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Cos] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Cosh] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Sin] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Sinh] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Tan] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Tanh] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Exp] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Ln] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Log10] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Sqrt] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Power] = new(ScalarType.Float64, [ScalarType.Float64, ScalarType.Float64], 2, true, SqlVolatility.Immutable),
        [FunctionId.Atan2] = new(ScalarType.Float64, [ScalarType.Float64, ScalarType.Float64], 2, true, SqlVolatility.Immutable),
        [FunctionId.Pi] = new(ScalarType.Float64, [], 0, false, SqlVolatility.Immutable),
        [FunctionId.Ceil] = new(ScalarType.Float64, [ScalarType.Float64], 1, false, SqlVolatility.Immutable),
        [FunctionId.Floor] = new(ScalarType.Float64, [ScalarType.Float64], 1, false, SqlVolatility.Immutable),
        [FunctionId.BitAnd] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitOr] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitXor] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitNot] = new(ScalarType.Int32, [ScalarType.Int32], 1, false, SqlVolatility.Immutable),
        [FunctionId.Shl] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Shr] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.CharLength] = new(ScalarType.Int32, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.OctetLength] = new(ScalarType.Int32, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Substring] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Mid] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Replace] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Text], 2, false, SqlVolatility.Immutable),
        [FunctionId.Trim] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Ltrim] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Rtrim] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Reverse] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.BinaryLength] = new(ScalarType.Int32, [ScalarType.Binary], 1, false, SqlVolatility.Immutable),
        [FunctionId.BinaryOctetLength] = new(ScalarType.Int32, [ScalarType.Binary], 1, false, SqlVolatility.Immutable),
        [FunctionId.BinaryBitLength] = new(ScalarType.Int32, [ScalarType.Binary], 1, false, SqlVolatility.Immutable),
        [FunctionId.BinarySubstring] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BinaryConcat] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, false, SqlVolatility.Immutable),
        [FunctionId.BinaryMd5] = new(ScalarType.Binary, [ScalarType.Binary], 1, false, SqlVolatility.Immutable),
        [FunctionId.DateAdd] = new(ScalarType.Date, [ScalarType.Date, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.DateSub] = new(ScalarType.Date, [ScalarType.Date, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.Year] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Month] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Day] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.CurrentDate] = new(ScalarType.Date, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentCatalog] = new(ScalarType.Text, [], 0, true, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentSchema] = new(ScalarType.Text, [], 0, true, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentUser] = new(ScalarType.Text, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.Uuid] = new(ScalarType.Uuid, [], 0, false, SqlVolatility.Volatile),
        [FunctionId.UuidToBin] = new(ScalarType.Binary, [ScalarType.Uuid], 1, false, SqlVolatility.Immutable),
        [FunctionId.BinToUuid] = new(ScalarType.Uuid, [ScalarType.Binary], 1, true, SqlVolatility.Immutable),
    }.ToFrozenDictionary();

    internal static ScalarFunctionSignature? Signature(FunctionId operation) => Signatures.GetValueOrDefault(operation);

    internal static Field<int> ShiftCount(int count) =>
        ExpressionOperand.Capture(CheckedShift(count), SqlTypes.Int32);
    internal static Field<int?> ShiftCount(int? count) =>
        ExpressionOperand.Capture(count is null ? null : (int?)CheckedShift(count.Value), SqlTypes.NullableInt32);
    private static int CheckedShift(int count) => count is >= 0 and < 32 ? count :
        throw Diagnostics.Range("KORM-QUERY-002", nameof(count), "A 32-bit shift requires an offset from 0 through 31.");

    internal static Field<T> Create<T>(FunctionId operation, SqlType<T> result, params IField[] arguments)
    {
        var values = ParameterValues.Empty;
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(arguments.Length);
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>(arguments.Length);
        foreach (var argument in arguments)
        {
            var source = QueryProjection.Payload(argument);
            nodes.Add(source.Node);
            types.Add(argument.TypeDescriptor);
            values = ParameterValues.MergeCaptured(values, source.Captured);
        }
        var node = SqlSemanticBuilder.ScalarFunction(operation, nodes.MoveToImmutable(), types.MoveToImmutable(), result.Descriptor);
        return new(result, node, values);
    }

    internal static SqlTypeDescriptor Descriptor(ScalarType type, bool nullable) => type switch
    {
        ScalarType.Float64 => nullable ? SqlTypes.NullableFloat64.Descriptor : SqlTypes.Float64.Descriptor,
        ScalarType.Int32 => nullable ? SqlTypes.NullableInt32.Descriptor : SqlTypes.Int32.Descriptor,
        ScalarType.Text => nullable ? SqlTypes.NullableText.Descriptor : SqlTypes.Text.Descriptor,
        ScalarType.Binary => nullable ? SqlTypes.NullableBinary.Descriptor : SqlTypes.Binary.Descriptor,
        ScalarType.Date => nullable ? SqlTypes.NullableDate.Descriptor : SqlTypes.Date.Descriptor,
        ScalarType.Uuid => nullable ? SqlTypes.NullableUuid.Descriptor : SqlTypes.Uuid.Descriptor,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}

internal static partial class SqlSemanticBuilder
{
    static partial void ClassifyScalarFunction(FunctionId function, ref (SqlVolatility Volatility, bool MayRaise)? effects)
    {
        if (ScalarFunctions.Signature(function) is { } signature)
            effects = (signature.Volatility, function is not (FunctionId.CurrentSchema or FunctionId.CurrentCatalog
                or FunctionId.CurrentUser or FunctionId.CurrentDate or FunctionId.Uuid or FunctionId.Pi));
    }

    internal static FunctionNode ScalarFunction(FunctionId operation, ImmutableArray<SqlNode> arguments,
        ImmutableArray<SqlTypeDescriptor> types, SqlTypeDescriptor result)
    {
        var spec = ScalarFunctions.Signature(operation);
        if (spec is null || types.IsDefault || arguments.IsDefault || arguments.Length != types.Length ||
            types.Length < spec.MinimumArguments || types.Length > spec.Inputs.Length)
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "Unknown function or invalid scalar function arity.");
        bool nullable = spec.MayReturnNull;
        for (int i = 0; i < types.Length; ++i)
        {
            var type = types[i];
            var expected = ScalarFunctions.Descriptor(spec.Inputs[i], type.Nullability == SqlNullability.Nullable);
            if (type.Id != expected.Id || type.ClrIdentity != expected.ClrIdentity || type.Nullability != expected.Nullability ||
                type.Facets.Domain is not null || type.Facets.ElementType is not null)
                throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "A scalar operand has an incompatible SQL type.")
                    { ExpressionPath = $"Arguments[{i}]" };
            nullable |= type.Nullability == SqlNullability.Nullable;
        }
        if (result != ScalarFunctions.Descriptor(spec.Result, nullable))
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "The declared result differs from the scalar function type rule.");
        if (operation is FunctionId.Shl or FunctionId.Shr && arguments[1] is LiteralNode { Value: TypedLiteral.IntegerValue { Value: < 0 or >= 32 } })
            throw Diagnostics.Range("KORM-QUERY-002", nameof(arguments), "A 32-bit shift requires an offset from 0 through 31.");
        return Function(operation, arguments, result, conversionId: null, distinct: false);
    }
}
