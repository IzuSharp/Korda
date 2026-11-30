using System.Numerics;
// SQL type semantics reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177),
// org.jooq.DataType and impl.{SQLDataType,DefaultDataType,AbstractDataType} (Apache-2.0).
// Independent CLR implementation: SQL identity and facets are explicit; the provider owns all transport.
namespace Korda.Orm;

/// <summary>Defines provider-independent SQL types and the policies for capturing their values.</summary>
public static class SqlTypes
{
    /// <summary>The required SQL int8 type.</summary>
    public static SqlType<sbyte> Int8 { get; } = BuiltIn<sbyte>("int8");
    /// <summary>The nullable SQL int8 type.</summary>
    public static SqlType<sbyte?> NullableInt8 { get; } = Nullable(Int8);

    /// <summary>The required SQL uint8 type.</summary>
    public static SqlType<byte> UInt8 { get; } = BuiltIn<byte>("uint8");
    /// <summary>The nullable SQL uint8 type.</summary>
    public static SqlType<byte?> NullableUInt8 { get; } = Nullable(UInt8);

    /// <summary>The required SQL uint16 type.</summary>
    public static SqlType<ushort> UInt16 { get; } = BuiltIn<ushort>("uint16");
    /// <summary>The nullable SQL uint16 type.</summary>
    public static SqlType<ushort?> NullableUInt16 { get; } = Nullable(UInt16);

    /// <summary>The required SQL uint32 type.</summary>
    public static SqlType<uint> UInt32 { get; } = BuiltIn<uint>("uint32");
    /// <summary>The nullable SQL uint32 type.</summary>
    public static SqlType<uint?> NullableUInt32 { get; } = Nullable(UInt32);

    /// <summary>The required arbitrary-precision SQL integer type.</summary>
    public static SqlType<BigInteger> DecimalInteger { get; } = BuiltIn<BigInteger>("decimal-integer");
    /// <summary>The nullable arbitrary-precision SQL integer type.</summary>
    public static SqlType<BigInteger?> NullableDecimalInteger { get; } = Nullable(DecimalInteger);

    /// <summary>The required SQL int16 type.</summary>
    public static SqlType<short> Int16 { get; } = BuiltIn<short>("int16");
    /// <summary>The nullable SQL int16 type.</summary>
    public static SqlType<short?> NullableInt16 { get; } = Nullable(Int16);

    /// <summary>The required SQL int32 type.</summary>
    public static SqlType<int> Int32 { get; } = BuiltIn<int>("int32");
    /// <summary>The nullable SQL int32 type.</summary>
    public static SqlType<int?> NullableInt32 { get; } = Nullable(Int32);

    /// <summary>The required SQL int64 type.</summary>
    public static SqlType<long> Int64 { get; } = BuiltIn<long>("int64");
    /// <summary>The nullable SQL int64 type.</summary>
    public static SqlType<long?> NullableInt64 { get; } = Nullable(Int64);

    /// <summary>The required SQL uint64 type.</summary>
    public static SqlType<ulong> UInt64 { get; } = BuiltIn<ulong>("uint64");
    /// <summary>The nullable SQL uint64 type.</summary>
    public static SqlType<ulong?> NullableUInt64 { get; } = Nullable(UInt64);

    /// <summary>The required SQL boolean type.</summary>
    public static SqlType<bool> Boolean { get; } = BuiltIn<bool>("boolean");
    /// <summary>The nullable SQL boolean type.</summary>
    public static SqlType<bool?> NullableBoolean { get; } = Nullable(Boolean);

    /// <summary>The required SQL float32 type.</summary>
    public static SqlType<float> Float32 { get; } = BuiltIn<float>("float32");
    /// <summary>The nullable SQL float32 type.</summary>
    public static SqlType<float?> NullableFloat32 { get; } = Nullable(Float32);

    /// <summary>The required SQL float64 type.</summary>
    public static SqlType<double> Float64 { get; } = BuiltIn<double>("float64");
    /// <summary>The nullable SQL float64 type.</summary>
    public static SqlType<double?> NullableFloat64 { get; } = Nullable(Float64);

    /// <summary>The required SQL decimal type.</summary>
    public static SqlType<decimal> Decimal { get; } = BuiltIn<decimal>("decimal");
    /// <summary>The nullable SQL decimal type.</summary>
    public static SqlType<decimal?> NullableDecimal { get; } = Nullable(Decimal);

    /// <summary>The required SQL text type.</summary>
    public static SqlType<string> Text { get; } = BuiltIn<string>("text");
    /// <summary>The nullable SQL text type.</summary>
    public static SqlType<string?> NullableText { get; } = NullableReference(Text);

    /// <summary>The required SQL binary type.</summary>
    public static SqlType<byte[]> Binary { get; } = BuiltIn<byte[]>("binary");
    /// <summary>The nullable SQL binary type.</summary>
    public static SqlType<byte[]?> NullableBinary { get; } = NullableReference(Binary);

    /// <summary>The required PostgreSQL physical tuple location.</summary>
    public static SqlType<SqlTupleId> TupleId { get; } = BuiltIn<SqlTupleId>("postgresql.tid");
    /// <summary>The nullable PostgreSQL physical tuple location.</summary>
    public static SqlType<SqlTupleId?> NullableTupleId { get; } = Nullable(TupleId);

    /// <summary>The required SQL uuid type.</summary>
    public static SqlType<Guid> Uuid { get; } = BuiltIn<Guid>("uuid");
    /// <summary>The nullable SQL uuid type.</summary>
    public static SqlType<Guid?> NullableUuid { get; } = Nullable(Uuid);

    /// <summary>The required SQL date type.</summary>
    public static SqlType<DateOnly> Date { get; } = BuiltIn<DateOnly>("date");
    /// <summary>The nullable SQL date type.</summary>
    public static SqlType<DateOnly?> NullableDate { get; } = Nullable(Date);

    /// <summary>The required SQL time type.</summary>
    public static SqlType<TimeOnly> Time { get; } = BuiltIn<TimeOnly>("time", new(Precision: 6));
    /// <summary>The nullable SQL time type.</summary>
    public static SqlType<TimeOnly?> NullableTime { get; } = Nullable(Time);

    /// <summary>The required SQL time-with-time-zone type with microsecond precision.</summary>
    public static SqlType<SqlOffsetTime> OffsetTime { get; } = Define<SqlOffsetTime>(
        new(new("timetz"), typeof(SqlOffsetTime), SqlNullability.NonNull, new(Precision: 6)), static value => value);

    /// <summary>The nullable SQL time-with-time-zone type with microsecond precision.</summary>
    public static SqlType<SqlOffsetTime?> NullableOffsetTime { get; } = Nullable(OffsetTime);

    /// <summary>The signed day-to-second duration with microsecond precision.</summary>
    public static SqlType<TimeSpan> DayToSecond { get; } = Define<TimeSpan>(
        new(new("interval-day-second"), typeof(TimeSpan), SqlNullability.NonNull, new(Precision: 6)), static value => value);

    /// <summary>The nullable signed day-to-second duration with microsecond precision.</summary>
    public static SqlType<TimeSpan?> NullableDayToSecond { get; } = Nullable(DayToSecond);

    /// <summary>The required SQL timestamp type.</summary>
    public static SqlType<DateTime> Timestamp { get; } = BuiltIn<DateTime>("timestamp", new(Precision: 6));
    /// <summary>The nullable SQL timestamp type.</summary>
    public static SqlType<DateTime?> NullableTimestamp { get; } = Nullable(Timestamp);

    /// <summary>The required SQL timestamptz type.</summary>
    public static SqlType<DateTimeOffset> TimestampTz { get; } = BuiltIn<DateTimeOffset>("timestamptz", new(Precision: 6));
    /// <summary>The nullable SQL timestamptz type.</summary>
    public static SqlType<DateTimeOffset?> NullableTimestampTz { get; } = Nullable(TimestampTz);

    private static SqlType<T> BuiltIn<T>(string id, TypeFacets? facets = null) =>
        Define<T>(new SqlTypeDescriptor(new(id), typeof(T), SqlNullability.NonNull, facets ?? new()));

    /// <summary>Defines a closed SQL type with its built-in snapshot policy, when one is known.</summary>
    public static SqlType<T> Define<T>(SqlTypeDescriptor descriptor) =>
        new(SqlTypeRules.Validate<T>(descriptor), ValueSnapshots.Default<T>());

    /// <summary>Defines a closed SQL type with an explicit policy for copying non-null inputs.</summary>
    public static SqlType<T> Define<T>(SqlTypeDescriptor descriptor, Func<T, T> snapshot) =>
        new(SqlTypeRules.Validate<T>(descriptor), snapshot ?? throw SqlTypeRules.Invalid(nameof(snapshot)));

    /// <summary>Defines a closed SQL type with the snapshot policy of another type with the same carrier.</summary>
    public static SqlType<T> Define<T>(SqlTypeDescriptor descriptor, SqlType<T> snapshotSource)
    {
        if (snapshotSource is null) throw SqlTypeRules.Invalid(nameof(snapshotSource));
        return new(SqlTypeRules.Validate<T>(descriptor), snapshotSource.Snapshot);
    }

    /// <summary>Lifts a value type and its existing capture policy to SQL NULL.</summary>
    public static SqlType<T?> Nullable<T>(SqlType<T> type) where T : struct
    {
        ArgumentNullException.ThrowIfNull(type);
        var descriptor = type.Descriptor;
        return new(new(descriptor.Id, typeof(T?), SqlNullability.Nullable, descriptor.Facets),
            type.Snapshot is { } copy ? value => value is T present ? copy(present) : null : null) { ArrayBaseType = type.ArrayBaseType };
    }

    /// <summary>Allows SQL NULL for a reference type while preserving its non-null capture policy.</summary>
    public static SqlType<T?> NullableReference<T>(SqlType<T> type) where T : class?
    {
        ArgumentNullException.ThrowIfNull(type);
        return new(type.Descriptor with { Nullability = SqlNullability.Nullable },
            type.Snapshot is { } copy ? value => value is null ? null : copy(value) : null) { ArrayBaseType = type.ArrayBaseType };
    }
}
