namespace Korda.Orm;

/// <summary>Constructs constants and runtime parameters for predefined SQL carrier types.</summary>
public static partial class Sql
{
    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<short> Value(short value) =>
        Value(value, SqlTypes.Int16);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<short> Literal(short value) =>
        Literal(value, SqlTypes.Int16);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<short?> Value(short? value) =>
        Value(value, SqlTypes.NullableInt16);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<short?> Literal(short? value) =>
        Literal(value, SqlTypes.NullableInt16);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<int> Value(int value) =>
        Value(value, SqlTypes.Int32);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<int> Literal(int value) =>
        Literal(value, SqlTypes.Int32);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<int?> Value(int? value) =>
        Value(value, SqlTypes.NullableInt32);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<int?> Literal(int? value) =>
        Literal(value, SqlTypes.NullableInt32);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<long> Value(long value) =>
        Value(value, SqlTypes.Int64);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<long> Literal(long value) =>
        Literal(value, SqlTypes.Int64);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<long?> Value(long? value) =>
        Value(value, SqlTypes.NullableInt64);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<long?> Literal(long? value) =>
        Literal(value, SqlTypes.NullableInt64);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<ulong> Value(ulong value) =>
        Value(value, SqlTypes.UInt64);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<ulong> Literal(ulong value) =>
        Literal(value, SqlTypes.UInt64);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<ulong?> Value(ulong? value) =>
        Value(value, SqlTypes.NullableUInt64);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<ulong?> Literal(ulong? value) =>
        Literal(value, SqlTypes.NullableUInt64);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<bool> Value(bool value) =>
        Value(value, SqlTypes.Boolean);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<bool> Literal(bool value) =>
        Literal(value, SqlTypes.Boolean);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<bool?> Value(bool? value) =>
        Value(value, SqlTypes.NullableBoolean);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<bool?> Literal(bool? value) =>
        Literal(value, SqlTypes.NullableBoolean);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<float> Value(float value) =>
        Value(value, SqlTypes.Float32);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<float> Literal(float value) =>
        Literal(value, SqlTypes.Float32);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<float?> Value(float? value) =>
        Value(value, SqlTypes.NullableFloat32);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<float?> Literal(float? value) =>
        Literal(value, SqlTypes.NullableFloat32);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<double> Value(double value) =>
        Value(value, SqlTypes.Float64);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<double> Literal(double value) =>
        Literal(value, SqlTypes.Float64);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<double?> Value(double? value) =>
        Value(value, SqlTypes.NullableFloat64);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<double?> Literal(double? value) =>
        Literal(value, SqlTypes.NullableFloat64);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<decimal> Value(decimal value) =>
        Value(value, SqlTypes.Decimal);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<decimal> Literal(decimal value) =>
        Literal(value, SqlTypes.Decimal);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<decimal?> Value(decimal? value) =>
        Value(value, SqlTypes.NullableDecimal);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<decimal?> Literal(decimal? value) =>
        Literal(value, SqlTypes.NullableDecimal);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<Guid> Value(Guid value) =>
        Value(value, SqlTypes.Uuid);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<Guid> Literal(Guid value) =>
        Literal(value, SqlTypes.Uuid);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<Guid?> Value(Guid? value) =>
        Value(value, SqlTypes.NullableUuid);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<Guid?> Literal(Guid? value) =>
        Literal(value, SqlTypes.NullableUuid);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<DateOnly> Value(DateOnly value) =>
        Value(value, SqlTypes.Date);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<DateOnly> Literal(DateOnly value) =>
        Literal(value, SqlTypes.Date);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<DateOnly?> Value(DateOnly? value) =>
        Value(value, SqlTypes.NullableDate);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<DateOnly?> Literal(DateOnly? value) =>
        Literal(value, SqlTypes.NullableDate);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<TimeOnly> Value(TimeOnly value) =>
        Value(value, SqlTypes.Time);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<TimeOnly> Literal(TimeOnly value) =>
        Literal(value, SqlTypes.Time);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<TimeOnly?> Value(TimeOnly? value) =>
        Value(value, SqlTypes.NullableTime);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<TimeOnly?> Literal(TimeOnly? value) =>
        Literal(value, SqlTypes.NullableTime);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<DateTime> Value(DateTime value) =>
        Value(value, SqlTypes.Timestamp);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<DateTime> Literal(DateTime value) =>
        Literal(value, SqlTypes.Timestamp);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<DateTime?> Value(DateTime? value) =>
        Value(value, SqlTypes.NullableTimestamp);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<DateTime?> Literal(DateTime? value) =>
        Literal(value, SqlTypes.NullableTimestamp);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<DateTimeOffset> Value(DateTimeOffset value) =>
        Value(value, SqlTypes.TimestampTz);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<DateTimeOffset> Literal(DateTimeOffset value) =>
        Literal(value, SqlTypes.TimestampTz);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<DateTimeOffset?> Value(DateTimeOffset? value) =>
        Value(value, SqlTypes.NullableTimestampTz);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<DateTimeOffset?> Literal(DateTimeOffset? value) =>
        Literal(value, SqlTypes.NullableTimestampTz);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<string> Value(string value) =>
        Value(value, SqlTypes.Text);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<string> Literal(string value) =>
        Literal(value, SqlTypes.Text);

    /// <summary>Snapshots a runtime value into one bound SQL parameter.</summary>
    public static Field<byte[]> Value(byte[] value) =>
        Value(value, SqlTypes.Binary);

    /// <summary>Embeds a structural value using its canonical SQL literal representation.</summary>
    public static Field<byte[]> Literal(byte[] value) =>
        Literal(value, SqlTypes.Binary);

    /// <summary>Uses the supplied field only as a type witness for the captured runtime value.</summary>
    public static Field<T> Value<T>(T value, Field<T> type) =>
        Value(value, type.Type);

    /// <summary>Uses the supplied field only as a type witness for a structural literal.</summary>
    public static Field<T> Literal<T>(T value, Field<T> type) =>
        Literal(value, type.Type);

    /// <summary>Declares a named parameter using the supplied field only as a type witness.</summary>
    public static Param<T> Param<T>(string name, Field<T> type) =>
        Param(name, type.Type);

    /// <summary>Declares a fresh anonymous parameter of the specified SQL type.</summary>
    public static Param<T> Param<T>(SqlType<T> type) =>
        new("param", type) { IsNamed = false };

    /// <summary>Declares a fresh anonymous parameter using a field as a type witness.</summary>
    public static Param<T> Param<T>(Field<T> type) =>
        Param(type.Type);
}
