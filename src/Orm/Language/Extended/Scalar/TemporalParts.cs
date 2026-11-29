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
    internal static Field<T> Truncate<T>(Field<T> value, SqlDatePart part)
    {
        ArgumentNullException.ThrowIfNull(value);
        var node = SqlSemanticBuilder.TemporalTrunc(value.Node, value.TypeDescriptor, part);
        return new(value.Type, node, value.Captured);
    }

    internal static Field<TResult> Shift<TDate, TNumber, TResult>(FunctionId operation, Field<TDate> value, Field<TNumber> amount,
        SqlDatePart part, SqlType<TResult> result)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(amount);
        var node = SqlSemanticBuilder.TemporalShift(operation, value.Node, value.TypeDescriptor, amount.Node, amount.TypeDescriptor, part, result.Descriptor);
        return new(result, node, ParameterValues.MergeCaptured(value.Captured, amount.Captured));
    }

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

    internal static FunctionNode TemporalShift(FunctionId operation, SqlNode value, SqlTypeDescriptor type,
        SqlNode amount, SqlTypeDescriptor amountType, SqlDatePart part, SqlTypeDescriptor result)
    {
        if (!TemporalParts.IsShift(operation) || !TemporalParts.Truncatable(part))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalShift", "Unsupported temporal shift operation or structural unit.");
        bool date = operation is FunctionId.DateAdd or FunctionId.DateSub or FunctionId.LocalDateAdd or FunctionId.LocalDateSub;
        var family = date ? ScalarType.Date : ScalarType.Timestamp;
        var expected = ScalarFunctions.Descriptor(family, type.Nullability == SqlNullability.Nullable);
        if (type.Id != expected.Id || type.ClrIdentity != expected.ClrIdentity ||
            type.Facets.Domain is not null || type.Facets.ElementType is not null ||
            amountType != ScalarFunctions.Descriptor(ScalarType.Int32, amountType.Nullability == SqlNullability.Nullable) ||
            result != ScalarFunctions.Descriptor(family, true))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalShift", "Invalid SQL operand or result descriptor.");
        return Function(operation, [value, amount, TemporalParts.StructuralUnit(part)], result, null, false);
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
