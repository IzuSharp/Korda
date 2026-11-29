using System.Numerics;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<sbyte> Value(sbyte value) => Value(value, SqlTypes.Int8);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<sbyte> Literal(sbyte value) => Literal(value, SqlTypes.Int8);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<sbyte?> Value(sbyte? value) => Value(value, SqlTypes.NullableInt8);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<sbyte?> Literal(sbyte? value) => Literal(value, SqlTypes.NullableInt8);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<byte> Value(byte value) => Value(value, SqlTypes.UInt8);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<byte> Literal(byte value) => Literal(value, SqlTypes.UInt8);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<byte?> Value(byte? value) => Value(value, SqlTypes.NullableUInt8);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<byte?> Literal(byte? value) => Literal(value, SqlTypes.NullableUInt8);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<ushort> Value(ushort value) => Value(value, SqlTypes.UInt16);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<ushort> Literal(ushort value) => Literal(value, SqlTypes.UInt16);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<ushort?> Value(ushort? value) => Value(value, SqlTypes.NullableUInt16);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<ushort?> Literal(ushort? value) => Literal(value, SqlTypes.NullableUInt16);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<uint> Value(uint value) => Value(value, SqlTypes.UInt32);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<uint> Literal(uint value) => Literal(value, SqlTypes.UInt32);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<uint?> Value(uint? value) => Value(value, SqlTypes.NullableUInt32);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<uint?> Literal(uint? value) => Literal(value, SqlTypes.NullableUInt32);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<BigInteger> Value(BigInteger value) => Value(value, SqlTypes.DecimalInteger);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<BigInteger> Literal(BigInteger value) => Literal(value, SqlTypes.DecimalInteger);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<BigInteger?> Value(BigInteger? value) => Value(value, SqlTypes.NullableDecimalInteger);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<BigInteger?> Literal(BigInteger? value) => Literal(value, SqlTypes.NullableDecimalInteger);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<SqlOffsetTime> Value(SqlOffsetTime value) => Value(value, SqlTypes.OffsetTime);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<SqlOffsetTime> Literal(SqlOffsetTime value) => Literal(value, SqlTypes.OffsetTime);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<SqlOffsetTime?> Value(SqlOffsetTime? value) => Value(value, SqlTypes.NullableOffsetTime);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<SqlOffsetTime?> Literal(SqlOffsetTime? value) => Literal(value, SqlTypes.NullableOffsetTime);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<TimeSpan> Value(TimeSpan value) => Value(value, SqlTypes.DayToSecond);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<TimeSpan> Literal(TimeSpan value) => Literal(value, SqlTypes.DayToSecond);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<TimeSpan?> Value(TimeSpan? value) => Value(value, SqlTypes.NullableDayToSecond);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<TimeSpan?> Literal(TimeSpan? value) => Literal(value, SqlTypes.NullableDayToSecond);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<JsonText> Value(JsonText value) => Value(value, JsonType);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<JsonText> Literal(JsonText value) => Literal(value, JsonType);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<JsonText?> Value(JsonText? value) => Value(value, NullableJsonType);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<JsonText?> Literal(JsonText? value) => Literal(value, NullableJsonType);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<JsonbText> Value(JsonbText value) => Value(value, JsonbType);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<JsonbText> Literal(JsonbText value) => Literal(value, JsonbType);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<JsonbText?> Value(JsonbText? value) => Value(value, NullableJsonbType);

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<JsonbText?> Literal(JsonbText? value) => Literal(value, NullableJsonbType);

    /// <summary>Captures the value in one typed binding.</summary>
    public static Field<SqlXml?> Value(SqlXml? value) => Value(value, SqlTypes.NullableReference(SqlXml.Type));

    /// <summary>Embeds the value as a typed structural literal.</summary>
    public static Field<SqlXml?> Literal(SqlXml? value) => Literal(value, SqlTypes.NullableReference(SqlXml.Type));
}
