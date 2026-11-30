using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Korda.Orm;

internal enum ScalarType { Float64, Int32, Int64, Text, Binary, Date, Time, Timestamp, TimestampTz, OffsetTime, Uuid }
internal sealed record ScalarFunctionSignature(ScalarType Result, ImmutableArray<ScalarType> Inputs,
    int MinimumArguments, bool MayReturnNull, SqlVolatility Volatility, bool Variadic = false);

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
        [FunctionId.Trim] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Ltrim] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Rtrim] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text], 1, false, SqlVolatility.Immutable),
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
        [FunctionId.Cbrt] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Cot] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Deg] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Rad] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Square] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Acot] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Acoth] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Coth] = new(ScalarType.Float64, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.Root] = new(ScalarType.Float64, [ScalarType.Float64, ScalarType.Float64], 2, true, SqlVolatility.Immutable),
        [FunctionId.Log] = new(ScalarType.Float64, [ScalarType.Float64, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.Sign] = new(ScalarType.Int32, [ScalarType.Float64], 1, true, SqlVolatility.Immutable),
        [FunctionId.E] = new(ScalarType.Float64, [], 0, false, SqlVolatility.Immutable),
        [FunctionId.Tau] = new(ScalarType.Float64, [], 0, false, SqlVolatility.Immutable),
        [FunctionId.Rand] = new(ScalarType.Float64, [], 0, false, SqlVolatility.Volatile),
        [FunctionId.Minus] = new(ScalarType.Float64, [ScalarType.Float64], 1, false, SqlVolatility.Immutable),
        [FunctionId.Neg] = new(ScalarType.Float64, [ScalarType.Float64], 1, false, SqlVolatility.Immutable),
        [FunctionId.Abs] = new(ScalarType.Float64, [ScalarType.Float64], 1, false, SqlVolatility.Immutable),
        [FunctionId.Round] = new(ScalarType.Float64, [ScalarType.Float64, ScalarType.Int32], 1, false, SqlVolatility.Immutable),
        [FunctionId.Trunc] = new(ScalarType.Float64, [ScalarType.Float64, ScalarType.Int32], 1, false, SqlVolatility.Immutable),
        [FunctionId.WidthBucket] = new(ScalarType.Int32, [ScalarType.Float64, ScalarType.Float64, ScalarType.Float64, ScalarType.Int32], 4, true, SqlVolatility.Immutable),
        [FunctionId.BitNand] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitNor] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitXNor] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitGet] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.BitCount] = new(ScalarType.Int32, [ScalarType.Int32], 1, false, SqlVolatility.Immutable),
        [FunctionId.BitSet] = new(ScalarType.Int32, [ScalarType.Int32, ScalarType.Int32, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.Ascii] = new(ScalarType.Int32, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.BitLength] = new(ScalarType.Int32, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Chr] = new(ScalarType.Text, [ScalarType.Int32], 1, true, SqlVolatility.Immutable),
        [FunctionId.Space] = new(ScalarType.Text, [ScalarType.Int32], 1, true, SqlVolatility.Immutable),
        [FunctionId.Left] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Right] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Repeat] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Lower] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Upper] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Md5] = new(ScalarType.Text, [ScalarType.Text], 1, false, SqlVolatility.Immutable),
        [FunctionId.Concat] = new(ScalarType.Text, [ScalarType.Text], 0, false, SqlVolatility.Immutable, Variadic: true),
        [FunctionId.ConcatWs] = new(ScalarType.Text, [ScalarType.Text], 2, false, SqlVolatility.Immutable, Variadic: true),
        [FunctionId.SplitPart] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Int32], 3, false, SqlVolatility.Immutable),
        [FunctionId.SubstringIndex] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Int32], 3, false, SqlVolatility.Immutable),
        [FunctionId.Position] = new(ScalarType.Int32, [ScalarType.Text, ScalarType.Text, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.Translate] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Text], 3, false, SqlVolatility.Immutable),
        [FunctionId.Lpad] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32, ScalarType.Text], 2, false, SqlVolatility.Immutable),
        [FunctionId.Rpad] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Int32, ScalarType.Text], 2, false, SqlVolatility.Immutable),
        [FunctionId.RegexpReplaceAll] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Text], 3, false, SqlVolatility.Immutable),
        [FunctionId.RegexpReplaceFirst] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Text], 3, false, SqlVolatility.Immutable),
        [FunctionId.Overlay] = new(ScalarType.Text, [ScalarType.Text, ScalarType.Text, ScalarType.Int32, ScalarType.Int32], 3, false, SqlVolatility.Immutable),
        [FunctionId.ToHex] = new(ScalarType.Text, [ScalarType.Int32], 1, false, SqlVolatility.Immutable),
        [FunctionId.BinaryLtrim] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, false, SqlVolatility.Immutable),
        [FunctionId.BinaryRtrim] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, false, SqlVolatility.Immutable),
        [FunctionId.BinaryTrim] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, false, SqlVolatility.Immutable),
        [FunctionId.BinaryOverlay] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary, ScalarType.Int32, ScalarType.Int32], 3, false, SqlVolatility.Immutable),
        [FunctionId.BinaryPosition] = new(ScalarType.Int32, [ScalarType.Binary, ScalarType.Binary, ScalarType.Int32], 2, false, SqlVolatility.Immutable),
        [FunctionId.DayOfWeek] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.DayOfYear] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.IsoDayOfWeek] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Century] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Decade] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Millennium] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Quarter] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Week] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Epoch] = new(ScalarType.Int32, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Microsecond] = new(ScalarType.Int32, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.Millisecond] = new(ScalarType.Int32, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.Timezone] = new(ScalarType.Int32, [ScalarType.OffsetTime], 1, false, SqlVolatility.Immutable),
        [FunctionId.TimezoneHour] = new(ScalarType.Int32, [ScalarType.OffsetTime], 1, false, SqlVolatility.Immutable),
        [FunctionId.TimezoneMinute] = new(ScalarType.Int32, [ScalarType.OffsetTime], 1, false, SqlVolatility.Immutable),
        [FunctionId.OffsetDateTime] = new(ScalarType.TimestampTz, [ScalarType.TimestampTz], 1, false, SqlVolatility.Immutable),
        [FunctionId.CurrentOffsetDateTime] = new(ScalarType.TimestampTz, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.EpochLarge] = new(ScalarType.Int64, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Hour] = new(ScalarType.Int32, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.Minute] = new(ScalarType.Int32, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.Second] = new(ScalarType.Int32, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.DateDiff] = new(ScalarType.Int32, [ScalarType.Date, ScalarType.Date], 2, false, SqlVolatility.Immutable),
        [FunctionId.LocalDateDiff] = new(ScalarType.Int32, [ScalarType.Date, ScalarType.Date], 2, false, SqlVolatility.Immutable),
        [FunctionId.LocalDateAdd] = new(ScalarType.Date, [ScalarType.Date, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.LocalDateSub] = new(ScalarType.Date, [ScalarType.Date, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.CurrentLocalDate] = new(ScalarType.Date, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentLocalTime] = new(ScalarType.Time, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentTime] = new(ScalarType.Time, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentTimestamp] = new(ScalarType.Timestamp, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentLocalDateTime] = new(ScalarType.Timestamp, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.Now] = new(ScalarType.Timestamp, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.CurrentInstant] = new(ScalarType.TimestampTz, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.Date] = new(ScalarType.Date, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.LocalDate] = new(ScalarType.Date, [ScalarType.Date], 1, false, SqlVolatility.Immutable),
        [FunctionId.Time] = new(ScalarType.Time, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.LocalTime] = new(ScalarType.Time, [ScalarType.Time], 1, false, SqlVolatility.Immutable),
        [FunctionId.Timestamp] = new(ScalarType.Timestamp, [ScalarType.Timestamp], 1, false, SqlVolatility.Immutable),
        [FunctionId.LocalDateTime] = new(ScalarType.Timestamp, [ScalarType.Timestamp], 1, false, SqlVolatility.Immutable),
        [FunctionId.Instant] = new(ScalarType.TimestampTz, [ScalarType.TimestampTz], 1, false, SqlVolatility.Immutable),
        [FunctionId.CurrentOffsetTime] = new(ScalarType.OffsetTime, [], 0, false, SqlVolatility.StablePerStatement),
        [FunctionId.OffsetTime] = new(ScalarType.OffsetTime, [ScalarType.OffsetTime], 1, false, SqlVolatility.Immutable),
        [FunctionId.ToDate] = new(ScalarType.Date, [ScalarType.Text, ScalarType.Text], 2, false, SqlVolatility.StablePerStatement),
        [FunctionId.ToLocalDate] = new(ScalarType.Date, [ScalarType.Text, ScalarType.Text], 2, false, SqlVolatility.StablePerStatement),
        [FunctionId.ToTimestamp] = new(ScalarType.Timestamp, [ScalarType.Text, ScalarType.Text], 2, false, SqlVolatility.StablePerStatement),
        [FunctionId.ToLocalDateTime] = new(ScalarType.Timestamp, [ScalarType.Text, ScalarType.Text], 2, false, SqlVolatility.StablePerStatement),
        [FunctionId.ToChar] = new(ScalarType.Text, [ScalarType.Date, ScalarType.Text], 1, false, SqlVolatility.StablePerStatement),
        [FunctionId.Digits] = new(ScalarType.Text, [ScalarType.Int32], 1, false, SqlVolatility.Immutable),
        [FunctionId.VendorAesDecrypt] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, true, SqlVolatility.StablePerStatement),
        [FunctionId.VendorAesEncrypt] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, true, SqlVolatility.StablePerStatement),
        [FunctionId.VendorCompress] = new(ScalarType.Binary, [ScalarType.Binary], 1, true, SqlVolatility.Immutable),
        [FunctionId.VendorDecode] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, false, SqlVolatility.Immutable),
        [FunctionId.VendorDesDecrypt] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 1, true, SqlVolatility.StablePerStatement),
        [FunctionId.VendorDesEncrypt] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 1, true, SqlVolatility.StablePerStatement),
        [FunctionId.VendorEncode] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Binary], 2, false, SqlVolatility.Immutable),
        [FunctionId.VendorPassword] = new(ScalarType.Binary, [ScalarType.Binary], 1, false, SqlVolatility.StablePerStatement),
        [FunctionId.VendorSha1] = new(ScalarType.Binary, [ScalarType.Binary], 1, false, SqlVolatility.Immutable),
        [FunctionId.VendorSha2] = new(ScalarType.Binary, [ScalarType.Binary, ScalarType.Int32], 2, true, SqlVolatility.Immutable),
        [FunctionId.VendorUncompress] = new(ScalarType.Binary, [ScalarType.Binary], 1, true, SqlVolatility.Immutable),
        [FunctionId.VendorUncompressedLength] = new(ScalarType.Int32, [ScalarType.Binary], 1, false, SqlVolatility.Immutable),
        [FunctionId.CubridDecr] = new(ScalarType.Int32, [ScalarType.Int32], 1, false, SqlVolatility.Volatile),
        [FunctionId.CubridIncr] = new(ScalarType.Int32, [ScalarType.Int32], 1, false, SqlVolatility.Volatile),
    }.ToFrozenDictionary();

    internal static ScalarFunctionSignature? Signature(FunctionId operation) => Signatures.GetValueOrDefault(operation);

    internal static Field<int> ShiftCount(int count) =>
        ExpressionOperand.Capture(CheckedShift(count), SqlTypes.Int32);
    internal static Field<int?> ShiftCount(int? count) =>
        ExpressionOperand.Capture(count is null ? null : (int?)CheckedShift(count.Value), SqlTypes.NullableInt32);
    private static int CheckedShift(int count) => count is >= 0 and < 32 ? count :
        throw Diagnostics.Range("KORM-QUERY-002", nameof(count), "A 32-bit shift requires an offset from 0 through 31.");

    internal static Field<string?> VariadicText(FunctionId operation, Field<string?>? first, IReadOnlyCollection<string?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return VariadicText(operation, first, values.Select(v => ExpressionOperand.Capture(v, SqlTypes.NullableText)).ToArray());
    }

    internal static Field<string?> VariadicText(FunctionId operation, Field<string?>? first, IReadOnlyCollection<Field<string?>> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var fields = new List<IField>(values.Count + (first is null ? 0 : 1));
        if (first is not null) fields.Add(first);
        foreach (var field in values)
            fields.Add(field ?? throw new ArgumentException("A SQL field handle is required.", nameof(values)));
        return Create(operation, SqlTypes.NullableText, fields.ToArray());
    }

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
        ScalarType.Int64 => nullable ? SqlTypes.NullableInt64.Descriptor : SqlTypes.Int64.Descriptor,
        ScalarType.Time => nullable ? SqlTypes.NullableTime.Descriptor : SqlTypes.Time.Descriptor,
        ScalarType.Timestamp => nullable ? SqlTypes.NullableTimestamp.Descriptor : SqlTypes.Timestamp.Descriptor,
        ScalarType.TimestampTz => nullable ? SqlTypes.NullableTimestampTz.Descriptor : SqlTypes.TimestampTz.Descriptor,
        ScalarType.OffsetTime => nullable ? SqlTypes.NullableOffsetTime.Descriptor : SqlTypes.OffsetTime.Descriptor,
        ScalarType.Uuid => nullable ? SqlTypes.NullableUuid.Descriptor : SqlTypes.Uuid.Descriptor,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}

internal static partial class SqlSemanticBuilder
{
    static partial void ClassifyScalarFunction(FunctionId function, ref (SqlVolatility Volatility, bool MayRaise)? effects)
    {
        if (TemporalParts.IsShift(function) || TemporalParts.IsDifference(function) || function is FunctionId.Extract or FunctionId.ExtractLarge) effects = (SqlVolatility.Immutable, true);
        else if (ScalarFunctions.Signature(function) is { } signature)
            effects = (signature.Volatility, function is not (FunctionId.CurrentSchema or FunctionId.CurrentCatalog
                or FunctionId.CurrentUser or FunctionId.CurrentDate or FunctionId.Uuid or FunctionId.Pi));
    }

    internal static FunctionNode ScalarFunction(FunctionId operation, ImmutableArray<SqlNode> arguments,
        ImmutableArray<SqlTypeDescriptor> types, SqlTypeDescriptor result)
    {
        var spec = ScalarFunctions.Signature(operation);
        if (spec is null || types.IsDefault || arguments.IsDefault || arguments.Length != types.Length ||
            types.Length < spec.MinimumArguments || !spec.Variadic && types.Length > spec.Inputs.Length)
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "Unknown function or invalid scalar function arity.");
        bool nullable = spec.MayReturnNull || operation == FunctionId.Concat && arguments.IsEmpty;
        for (int i = 0; i < types.Length; ++i)
        {
            var type = types[i];
            var input = spec.Inputs[spec.Variadic ? 0 : i];
            if (i == 0 && operation is (FunctionId.VendorSha1 or FunctionId.VendorSha2 or FunctionId.VendorPassword) &&
                type.Id == SqlTypes.Text.Descriptor.Id) input = ScalarType.Text;
            var expected = ScalarFunctions.Descriptor(input, type.Nullability == SqlNullability.Nullable);
            if (operation == FunctionId.OffsetTime && (type.Id != expected.Id || type.ClrIdentity != expected.ClrIdentity ||
                    type.Facets is not { Domain: null, ElementType: null, Scale: null, Length: null } || type.Facets.Precision > 9))
                throw new KordaOrmException("KORM-TYPE-001", "OffsetTime", "The field requires the portable timetz identity and valid precision.");
            if (type.Id != expected.Id || type.ClrIdentity != expected.ClrIdentity || type.Nullability != expected.Nullability ||
                type.Facets.Domain is not null || type.Facets.ElementType is not null)
                throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "A scalar operand has an incompatible SQL type.")
                    { ExpressionPath = $"Arguments[{i}]" };
            nullable |= (operation != FunctionId.ConcatWs || i == 0) && type.Nullability == SqlNullability.Nullable;
        }
        bool temporalIdentity = operation is FunctionId.Date or FunctionId.LocalDate or FunctionId.Time or FunctionId.LocalTime
            or FunctionId.Timestamp or FunctionId.LocalDateTime or FunctionId.Instant or FunctionId.OffsetDateTime or FunctionId.OffsetTime;
        if (temporalIdentity && types[0] != result)
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "A temporal identity constructor must preserve its operand's exact descriptor.");
        if (spec.Variadic && result.Nullability == SqlNullability.Nullable) nullable = true;
        if (operation is FunctionId.CubridIncr or FunctionId.CubridDecr && arguments[0] is not ColumnNode)
            throw new KordaOrmException("KORM-QUERY-002", "Cubrid", "The increment or decrement requires a physical column.");
        var resultType = operation is FunctionId.VendorSha1 or FunctionId.VendorSha2 or FunctionId.VendorPassword &&
            types[0].Id == SqlTypes.Text.Descriptor.Id ? ScalarType.Text : spec.Result;
        var expectedResult = temporalIdentity ? types[0] : ScalarFunctions.Descriptor(resultType, nullable);
        if (result != expectedResult)
            throw new KordaOrmException("KORM-QUERY-002", "ScalarFunction", "The declared result differs from the scalar function type rule.");
        if (operation is FunctionId.Shl or FunctionId.Shr or FunctionId.BitSet or FunctionId.BitGet && arguments[1] is LiteralNode { Value: TypedLiteral.IntegerValue { Value: < 0 or >= 32 } })
            throw Diagnostics.Range("KORM-QUERY-002", nameof(arguments), "A 32-bit shift requires an offset from 0 through 31.");
        return Function(operation, arguments, result, conversionId: null, distinct: false);
    }
}
