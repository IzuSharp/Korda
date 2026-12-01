namespace Korda.Orm;

/// <summary>Inspects registered SQL descriptor classifications and applies immutable storage facets.</summary>
public static partial class DataTypeOperations
{
    /// <summary>Tests the SQL descriptor's Integer type classification.</summary>
    public static bool IsInteger<T>(this SqlType<T> type) => SqlTypeInspection.IsInteger(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Float type classification.</summary>
    public static bool IsFloat<T>(this SqlType<T> type) => SqlTypeInspection.IsFloat(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Decimal type classification.</summary>
    public static bool IsDecimal<T>(this SqlType<T> type) => SqlTypeInspection.IsDecimal(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Numeric type classification.</summary>
    public static bool IsNumeric<T>(this SqlType<T> type) => SqlTypeInspection.IsNumeric(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Boolean type classification.</summary>
    public static bool IsBoolean<T>(this SqlType<T> type) => SqlTypeInspection.IsBoolean(type.Descriptor);

    /// <summary>Tests the SQL descriptor's String type classification.</summary>
    public static bool IsString<T>(this SqlType<T> type) => SqlTypeInspection.IsString(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Binary type classification.</summary>
    public static bool IsBinary<T>(this SqlType<T> type) => SqlTypeInspection.IsBinary(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Array type classification.</summary>
    public static bool IsArray<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "array";

    /// <summary>Tests the SQL descriptor's Date type classification.</summary>
    public static bool IsDate<T>(this SqlType<T> type) => SqlTypeInspection.IsDate(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Time type classification.</summary>
    public static bool IsTime<T>(this SqlType<T> type) => SqlTypeInspection.IsTime(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Timestamp type classification.</summary>
    public static bool IsTimestamp<T>(this SqlType<T> type) => SqlTypeInspection.IsTimestamp(type.Descriptor);

    /// <summary>Tests the SQL descriptor's TimeWithTimeZone type classification.</summary>
    public static bool IsTimeWithTimeZone<T>(this SqlType<T> type) => SqlTypeInspection.IsTimeWithTimeZone(type.Descriptor);

    /// <summary>Tests the SQL descriptor's TimestampWithTimeZone type classification.</summary>
    public static bool IsTimestampWithTimeZone<T>(this SqlType<T> type) => SqlTypeInspection.IsTimestampWithTimeZone(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Interval type classification.</summary>
    public static bool IsInterval<T>(this SqlType<T> type) => SqlTypeInspection.IsInterval(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Json type classification.</summary>
    public static bool IsJson<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "json" or "pg.jsonb";

    /// <summary>Tests the SQL descriptor's Xml type classification.</summary>
    public static bool IsXml<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "xml";

    /// <summary>Tests the SQL descriptor's Uuid type classification.</summary>
    public static bool IsUuid<T>(this SqlType<T> type) => SqlTypeInspection.IsUuid(type.Descriptor);

    /// <summary>Tests the SQL descriptor's DateTime type classification.</summary>
    public static bool IsDateTime<T>(this SqlType<T> type) => SqlTypeInspection.IsDateTime(type.Descriptor);

    /// <summary>Tests the SQL descriptor's Temporal type classification.</summary>
    public static bool IsTemporal<T>(this SqlType<T> type) => SqlTypeInspection.IsTemporal(type.Descriptor);

    /// <summary>Tests the SQL descriptor's support for length facets.</summary>
    public static bool HasLength<T>(this SqlType<T> type) => SqlTypeInspection.HasLength(type.Descriptor);

    /// <summary>Tests the SQL descriptor's support for precision facets.</summary>
    public static bool HasPrecision<T>(this SqlType<T> type) => SqlTypeInspection.HasPrecision(type.Descriptor);

    /// <summary>Tests the SQL descriptor's support for scale facets.</summary>
    public static bool HasScale<T>(this SqlType<T> type) => SqlTypeInspection.HasScale(type.Descriptor);

    /// <summary>Reads the declared length or zero if absent.</summary>
    public static int Length<T>(this SqlType<T> type) => SqlTypeInspection.Length(type.Descriptor);

    /// <summary>Whether this SQL type has an explicit length facet.</summary>
    public static bool LengthDefined<T>(this SqlType<T> type) => SqlTypeInspection.LengthDefined(type.Descriptor);

    /// <summary>Reads the declared precision or zero if absent.</summary>
    public static int Precision<T>(this SqlType<T> type) => SqlTypeInspection.Precision(type.Descriptor);

    /// <summary>Whether this SQL type has an explicit precision facet.</summary>
    public static bool PrecisionDefined<T>(this SqlType<T> type) => SqlTypeInspection.PrecisionDefined(type.Descriptor);

    /// <summary>Reads the declared scale or zero if absent.</summary>
    public static int Scale<T>(this SqlType<T> type) => SqlTypeInspection.Scale(type.Descriptor);

    /// <summary>Whether this SQL type has an explicit scale facet.</summary>
    public static bool ScaleDefined<T>(this SqlType<T> type) => SqlTypeInspection.ScaleDefined(type.Descriptor);

    /// <summary>Gets the declared SQL nullability.</summary>
    public static SqlNullability Nullability<T>(this SqlType<T> type) =>
        type.Descriptor.Nullability;

    /// <summary>Returns whether the database representation can admit NULL.</summary>
    public static bool Nullable<T>(this SqlType<T> type) => SqlTypeInspection.Nullable(type.Descriptor);

}

public static partial class DataTypeOperations
{
    /// <summary>Returns a SQL type with the specified length, retaining the original value ownership policy.</summary>
    public static SqlType<T> Length<T>(this SqlType<T> type, int length) =>
        SqlTypes.Define(SqlTypeInspection.SetLength(type.Descriptor, length), type);

    /// <summary>Returns a SQL type with declared fractional or numeric precision.</summary>
    public static SqlType<T> Precision<T>(this SqlType<T> type, int precision) =>
        SqlTypes.Define(SqlTypeInspection.SetPrecision(type.Descriptor, precision), type);

    /// <summary>Returns a decimal SQL type with the declared precision and scale.</summary>
    public static SqlType<T> Precision<T>(this SqlType<T> type, int precision, int scale) =>
        SqlTypes.Define(SqlTypeInspection.SetPrecisionScale(type.Descriptor, precision, scale), type);

    /// <summary>Returns a decimal SQL type with the declared scale.</summary>
    public static SqlType<T> Scale<T>(this SqlType<T> type, int scale) =>
        SqlTypes.Define(SqlTypeInspection.SetScale(type.Descriptor, scale), type);

}
