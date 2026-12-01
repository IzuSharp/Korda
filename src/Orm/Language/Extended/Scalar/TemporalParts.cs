namespace Korda.Orm;

/// <summary>A structural SQL calendar or clock unit from the pinned temporal operations.</summary>
public enum SqlDatePart
{
    /// <summary>The Year unit.</summary>
    Year = 0,
    /// <summary>The Month unit.</summary>
    Month = 1,
    /// <summary>The Day unit.</summary>
    Day = 2,
    /// <summary>The Hour unit.</summary>
    Hour = 3,
    /// <summary>The Minute unit.</summary>
    Minute = 4,
    /// <summary>The Second unit.</summary>
    Second = 5,
    /// <summary>The Millisecond unit.</summary>
    Millisecond = 6,
    /// <summary>The Microsecond unit.</summary>
    Microsecond = 7,
    /// <summary>The Nanosecond unit.</summary>
    Nanosecond = 8,
    /// <summary>The Millennium unit.</summary>
    Millennium = 9,
    /// <summary>The Century unit.</summary>
    Century = 10,
    /// <summary>The Decade unit.</summary>
    Decade = 11,
    /// <summary>The Epoch unit.</summary>
    Epoch = 12,
    /// <summary>The Quarter unit.</summary>
    Quarter = 13,
    /// <summary>The Week unit.</summary>
    Week = 14,
    /// <summary>The DayOfYear unit.</summary>
    DayOfYear = 15,
    /// <summary>The DayOfWeek unit.</summary>
    DayOfWeek = 16,
    /// <summary>The IsoDayOfWeek unit.</summary>
    IsoDayOfWeek = 17,
    /// <summary>The Timezone unit.</summary>
    Timezone = 18,
    /// <summary>The TimezoneHour unit.</summary>
    TimezoneHour = 19,
    /// <summary>The TimezoneMinute unit.</summary>
    TimezoneMinute = 20,
}

internal static class TemporalParts
{
    internal static Field<TResult> Extract<TValue, TResult>(FunctionId operation, Field<TValue> value, SqlDatePart part, SqlType<TResult> result)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(result);
        var node = SqlSemanticBuilder.TemporalExtract(operation, value.Node, value.TypeDescriptor, part, result.Descriptor);
        return new(result, node, value.Captured);
    }

    internal static int CheckedPrecision(int precision) =>
        precision is >= 0 and <= 6 ? precision :
            throw Diagnostics.Range("KORM-QUERY-002", nameof(precision), "Expected fractional precision zero through six.");

    internal static Field<DateTime> Clock(FunctionId operation, int precision) =>
        Clock(operation, ExpressionOperand.Capture(CheckedPrecision(precision), SqlTypes.Int32));

    internal static Field<DateTime> Clock(FunctionId operation, Field<int> precision)
    {
        ArgumentNullException.ThrowIfNull(precision);
        var node = SqlSemanticBuilder.TemporalClock(operation, precision.Node, precision.TypeDescriptor);
        var result = node.ResultType == SqlTypes.Timestamp.Descriptor ? SqlTypes.Timestamp : SqlTypes.Define(node.ResultType, SqlTypes.Timestamp);
        return new(result, node, precision.Captured);
    }

    internal static Field<T> Identity<T>(FunctionId operation, Field<T> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return ScalarFunctions.Create(operation, value.Type, value);
    }

    internal static Field<T> Truncate<T>(Field<T> value, SqlDatePart part)
    {
        ArgumentNullException.ThrowIfNull(value);
        var node = SqlSemanticBuilder.TemporalTrunc(value.Node, value.TypeDescriptor, part);
        return new(value.Type, node, value.Captured);
    }

    internal static Field<TResult> Shift<TDate, TNumber, TResult>(FunctionId operation, Field<TDate> value, Field<TNumber> amount,
        SqlDatePart? part, SqlType<TResult> result)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(amount);
        var node = SqlSemanticBuilder.TemporalShift(operation, value.Node, value.TypeDescriptor, amount.Node, amount.TypeDescriptor, part, result.Descriptor);
        return new(result, node, ParameterValues.MergeCaptured(value.Captured, amount.Captured));
    }

    internal static Field<TResult> Difference<TDate, TResult>(FunctionId operation, Field<TDate> start, Field<TDate> end,
        SqlDatePart part, SqlType<TResult> result)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);
        var node = SqlSemanticBuilder.TemporalDifference(operation, start.Node, start.TypeDescriptor, end.Node, end.TypeDescriptor, part, result.Descriptor);
        return new(result, node, ParameterValues.MergeCaptured(start.Captured, end.Captured));
    }

    internal static Field<TResult> Duration<TFirst, TSecond, TResult>(FunctionId operation, Field<TFirst> first,
        Field<TSecond> second, SqlType<TResult> prototype)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var node = SqlSemanticBuilder.TemporalDuration(operation, first.Node, first.TypeDescriptor, second.Node, second.TypeDescriptor);
        var result = node.ResultType == prototype.Descriptor ? prototype : SqlTypes.Define(node.ResultType, prototype);
        return new(result, node, ParameterValues.MergeCaptured(first.Captured, second.Captured));
    }

    internal static bool IsDifference(FunctionId id) => id is FunctionId.DateDiff or FunctionId.LocalDateDiff
        or FunctionId.LocalDateTimeDiff or FunctionId.TimestampDiff;

    internal static bool IsShift(FunctionId id) => id is FunctionId.DateAdd or FunctionId.DateSub or FunctionId.LocalDateAdd
        or FunctionId.LocalDateSub or FunctionId.TimestampAdd or FunctionId.TimestampSub or FunctionId.LocalDateTimeAdd or FunctionId.LocalDateTimeSub;

    internal static bool Truncatable(SqlDatePart part) => part is SqlDatePart.Year or SqlDatePart.Month or
        SqlDatePart.Day or SqlDatePart.Hour or SqlDatePart.Minute or SqlDatePart.Second;

    internal static LiteralNode StructuralUnit(SqlDatePart part) =>
        new(new TypedLiteral.IntegerValue((int)part), SqlTypes.Int32.Descriptor);
}

internal static partial class SqlSemanticBuilder
{
    internal static T UnaryPlus<T>(T value) where T : class => value ?? throw new ArgumentNullException(nameof(value));

    internal static FunctionNode TemporalExtract(FunctionId operation, SqlNode value, SqlTypeDescriptor type, SqlDatePart part, SqlTypeDescriptor result)
    {
        bool nullable = type.Nullability == SqlNullability.Nullable;
        var expected = type.Id.Value switch
        {
            "date" => ScalarType.Date, "time" => ScalarType.Time, "timestamp" => ScalarType.Timestamp,
            "timestamptz" => ScalarType.TimestampTz, "timetz" => ScalarType.OffsetTime,
            _ => throw new KordaOrmException("KORM-QUERY-002", "Extract", "Expected a portable temporal SQL identity.")
        };
        var operand = ScalarFunctions.Descriptor(expected, nullable);
        bool calendar = type.Id.Value is "date" or "timestamp" or "timestamptz";
        bool clock = type.Id.Value is not "date";
        bool permitted = part switch
        {
            SqlDatePart.Year or SqlDatePart.Month or SqlDatePart.Day or SqlDatePart.Quarter or SqlDatePart.Week or
            SqlDatePart.DayOfWeek or SqlDatePart.IsoDayOfWeek or SqlDatePart.DayOfYear or SqlDatePart.Century or
            SqlDatePart.Decade or SqlDatePart.Millennium => calendar,
            SqlDatePart.Hour or SqlDatePart.Minute or SqlDatePart.Second or SqlDatePart.Millisecond or
            SqlDatePart.Microsecond or SqlDatePart.Nanosecond => clock,
            SqlDatePart.Epoch => type.Id.Value is not "timetz",
            SqlDatePart.Timezone or SqlDatePart.TimezoneHour or SqlDatePart.TimezoneMinute => type.Id.Value is "timestamptz" or "timetz",
            _ => false
        };
        if (!permitted || type.ClrIdentity != operand.ClrIdentity || type.Nullability != operand.Nullability ||
            type.Facets.Domain is not null || type.Facets.ElementType is not null)
            throw new KordaOrmException("KORM-QUERY-002", "Extract", "The temporal descriptor cannot supply this date part.");
        var numeric = TemporalExtractNumericType(result) ??
            throw new KordaOrmException("KORM-QUERY-002", "Extract", "Expected a closed numeric SQL result.");
        bool optionalResult = result.Nullability == SqlNullability.Nullable;
        if (operation is not (FunctionId.Extract or FunctionId.ExtractLarge) || operation == FunctionId.ExtractLarge && result.Id.Value != "int64" ||
            nullable && !optionalResult || numeric.ClrIdentity != result.ClrIdentity || numeric.Nullability != result.Nullability ||
            result.Facets.Domain is not null || result.Facets.ElementType is not null)
            throw new KordaOrmException("KORM-QUERY-002", "Extract", "Invalid extraction result descriptor.");
        return Function(operation, [value, TemporalParts.StructuralUnit(part)], result, null, false);
    }

    internal static SqlTypeDescriptor? TemporalExtractNumericType(SqlTypeDescriptor result)
    {
        bool optionalResult = result.Nullability == SqlNullability.Nullable;
        return result.Id.Value switch
        {
            "int16" => optionalResult ? SqlTypes.NullableInt16.Descriptor : SqlTypes.Int16.Descriptor,
            "int32" => optionalResult ? SqlTypes.NullableInt32.Descriptor : SqlTypes.Int32.Descriptor,
            "int64" => optionalResult ? SqlTypes.NullableInt64.Descriptor : SqlTypes.Int64.Descriptor,
            "uint64" => optionalResult ? SqlTypes.NullableUInt64.Descriptor : SqlTypes.UInt64.Descriptor,
            "float32" => optionalResult ? SqlTypes.NullableFloat32.Descriptor : SqlTypes.Float32.Descriptor,
            "float64" => optionalResult ? SqlTypes.NullableFloat64.Descriptor : SqlTypes.Float64.Descriptor,
            "decimal" => optionalResult ? SqlTypes.NullableDecimal.Descriptor : SqlTypes.Decimal.Descriptor,
            _ => null
        };
    }

    internal static FunctionNode TemporalClock(FunctionId operation, SqlNode precision, SqlTypeDescriptor type)
    {
        if (operation is not (FunctionId.CurrentTimestamp or FunctionId.CurrentLocalDateTime or FunctionId.Now) || type != SqlTypes.Int32.Descriptor)
            throw new KordaOrmException("KORM-QUERY-002", "TemporalClock", "Expected a server clock and a required Int32 precision.");
        long p = precision is LiteralNode { Value: TypedLiteral.IntegerValue number } ? number.Value : 6;
        if (p is < 0 or > 6) throw Diagnostics.Range("KORM-QUERY-002", nameof(precision), "Expected fractional precision zero through six.");
        var result = SqlTypes.Timestamp.Descriptor with { Facets = new(Precision: (int)p) };
        return Function(operation, [precision], result, null, false);
    }

    internal static FunctionNode TemporalDuration(FunctionId operation, SqlNode first, SqlTypeDescriptor firstType,
        SqlNode second, SqlTypeDescriptor secondType)
    {
        if (operation is not (FunctionId.TimestampDiff or FunctionId.LocalDateTimeDiff))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalDuration", "Expected a local timestamp difference.");
        static bool Valid(SqlTypeDescriptor type)
        {
            var expected = type.Nullability == SqlNullability.Nullable ? SqlTypes.NullableTimestamp.Descriptor : SqlTypes.Timestamp.Descriptor;
            return type.Id == expected.Id && type.ClrIdentity == expected.ClrIdentity && type.Nullability == expected.Nullability &&
                type.Facets == new TypeFacets(Precision: type.Facets.Precision) && type.Facets.Precision is not (< 0 or > 6);
        }
        if (!Valid(firstType) || !Valid(secondType))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalDuration", "Each endpoint must be a portable local timestamp.");
        bool nullable = firstType.Nullability == SqlNullability.Nullable || secondType.Nullability == SqlNullability.Nullable;
        var result = nullable ? SqlTypes.NullableDayToSecond.Descriptor : SqlTypes.DayToSecond.Descriptor;
        int precision = Math.Max(firstType.Facets.Precision ?? 6, secondType.Facets.Precision ?? 6);
        return Function(operation, [first, second], result with { Facets = new(Precision: precision) }, null, false);
    }

    internal static FunctionNode TemporalDifference(FunctionId operation, SqlNode start, SqlTypeDescriptor startType,
        SqlNode end, SqlTypeDescriptor endType, SqlDatePart part, SqlTypeDescriptor result)
    {
        if (!TemporalParts.IsDifference(operation) || !TemporalParts.Truncatable(part))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalDifference", "Invalid temporal difference or structural unit.");
        bool date = operation is FunctionId.DateDiff or FunctionId.LocalDateDiff;
        bool nullable = startType.Nullability == SqlNullability.Nullable;
        var expected = ScalarFunctions.Descriptor(date ? ScalarType.Date : ScalarType.Timestamp, nullable);
        if (startType.Id != expected.Id || startType.ClrIdentity != expected.ClrIdentity || startType != endType ||
            startType.Facets.Domain is not null || startType.Facets.ElementType is not null || result != ScalarFunctions.Descriptor(ScalarType.Int32, nullable))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalDifference", "The endpoints require compatible temporal descriptors.");
        return Function(operation, [start, end, TemporalParts.StructuralUnit(part)], result, null, false);
    }

    internal static FunctionNode TemporalShift(FunctionId operation, SqlNode value, SqlTypeDescriptor type,
        SqlNode amount, SqlTypeDescriptor amountType, SqlDatePart? part, SqlTypeDescriptor result)
    {
        if (!TemporalParts.IsShift(operation) || part.HasValue && !TemporalParts.Truncatable(part.Value))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalShift", "Unsupported temporal shift operation or structural unit.");
        bool date = operation is FunctionId.DateAdd or FunctionId.DateSub or FunctionId.LocalDateAdd or FunctionId.LocalDateSub;
        var family = date ? ScalarType.Date : ScalarType.Timestamp;
        var expected = ScalarFunctions.Descriptor(family, type.Nullability == SqlNullability.Nullable);
        if (type.Id != expected.Id || type.ClrIdentity != expected.ClrIdentity ||
            type.Facets.Domain is not null || type.Facets.ElementType is not null ||
            amountType != ScalarFunctions.Descriptor(ScalarType.Int32, amountType.Nullability == SqlNullability.Nullable) ||
            result != ScalarFunctions.Descriptor(family, true))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalShift", "Invalid SQL operand or result descriptor.");
        return Function(operation, part is { } unit ? [value, amount, TemporalParts.StructuralUnit(unit)] : [value, amount], result, null, false);
    }

    internal static FunctionNode TemporalTrunc(SqlNode value, SqlTypeDescriptor type, SqlDatePart part)
    {
        if (type.Id.Value is not ("date" or "timestamp") || type.Facets.Domain is not null || type.Facets.ElementType is not null)
            throw new KordaOrmException("KORM-QUERY-002", "Trunc", "A portable date or local timestamp is required.");
        var required = ScalarFunctions.Descriptor(type.Id.Value == "date" ? ScalarType.Date : ScalarType.Timestamp,
            type.Nullability == SqlNullability.Nullable);
        if (type.ClrIdentity != required.ClrIdentity)
            throw new KordaOrmException("KORM-QUERY-002", "Trunc", "Temporal SQL identity and carrier differ.");
        if (!TemporalParts.Truncatable(part))
            throw Diagnostics.Range("KORM-QUERY-002", nameof(part), "Unsupported truncation unit for this temporal value.");
        return Function(FunctionId.Trunc, [value, TemporalParts.StructuralUnit(part)], type, null, false);
    }
}
