namespace Korda.Orm;

/// <summary>Inspects registered SQL descriptor classifications and applies immutable storage facets.</summary>
public static partial class DataTypeOperations
{
    /// <summary>Tests the SQL descriptor's Integer type classification.</summary>
    public static bool IsInteger<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "int8" or "int16" or "int32" or "int64" or "uint8" or "uint16" or "uint32" or "uint64";

    /// <summary>Tests the SQL descriptor's Float type classification.</summary>
    public static bool IsFloat<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "float32" or "float64";

    /// <summary>Tests the SQL descriptor's Decimal type classification.</summary>
    public static bool IsDecimal<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "decimal" or "decimal-integer";

    /// <summary>Tests the SQL descriptor's Numeric type classification.</summary>
    public static bool IsNumeric<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "int8" or "int16" or "int32" or "int64" or "uint8" or "uint16" or "uint32" or "uint64" or "float32" or "float64" or "decimal" or "decimal-integer";

    /// <summary>Tests the SQL descriptor's Boolean type classification.</summary>
    public static bool IsBoolean<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "boolean";

    /// <summary>Tests the SQL descriptor's String type classification.</summary>
    public static bool IsString<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "text";

    /// <summary>Tests the SQL descriptor's Binary type classification.</summary>
    public static bool IsBinary<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "binary";

    /// <summary>Tests the SQL descriptor's Array type classification.</summary>
    public static bool IsArray<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "array";

    /// <summary>Tests the SQL descriptor's Date type classification.</summary>
    public static bool IsDate<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "date";

    /// <summary>Tests the SQL descriptor's Time type classification.</summary>
    public static bool IsTime<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "time";

    /// <summary>Tests the SQL descriptor's Timestamp type classification.</summary>
    public static bool IsTimestamp<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "timestamp";

    /// <summary>Tests the SQL descriptor's TimeWithTimeZone type classification.</summary>
    public static bool IsTimeWithTimeZone<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "timetz";

    /// <summary>Tests the SQL descriptor's TimestampWithTimeZone type classification.</summary>
    public static bool IsTimestampWithTimeZone<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "timestamptz";

    /// <summary>Tests the SQL descriptor's Interval type classification.</summary>
    public static bool IsInterval<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "interval" or "interval-day-second";

    /// <summary>Tests the SQL descriptor's Json type classification.</summary>
    public static bool IsJson<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "json" or "pg.jsonb";

    /// <summary>Tests the SQL descriptor's Xml type classification.</summary>
    public static bool IsXml<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "xml";

    /// <summary>Tests the SQL descriptor's Uuid type classification.</summary>
    public static bool IsUuid<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "uuid";

    /// <summary>Tests the SQL descriptor's DateTime type classification.</summary>
    public static bool IsDateTime<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "date" or "time" or "timetz" or "timestamp" or "timestamptz";

    /// <summary>Tests the SQL descriptor's Temporal type classification.</summary>
    public static bool IsTemporal<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "date" or "time" or "timetz" or "timestamp" or "timestamptz" or "interval";

    /// <summary>Tests the SQL descriptor's support for length facets.</summary>
    public static bool HasLength<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "text" or "binary";

    /// <summary>Tests the SQL descriptor's support for precision facets.</summary>
    public static bool HasPrecision<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "decimal" or "time" or "timetz" or "timestamp" or "timestamptz";

    /// <summary>Tests the SQL descriptor's support for scale facets.</summary>
    public static bool HasScale<T>(this SqlType<T> type) =>
        type.Descriptor.Id.Value is "decimal" or "decimal-integer";

    /// <summary>Reads the declared length or zero if absent.</summary>
    public static int Length<T>(this SqlType<T> type) =>
        type.Descriptor.Facets.Length ?? 0;

    /// <summary>Whether this SQL type has an explicit length facet.</summary>
    public static bool LengthDefined<T>(this SqlType<T> type) =>
        type.HasLength() && type.Descriptor.Facets.Length.HasValue;

    /// <summary>Reads the declared precision or zero if absent.</summary>
    public static int Precision<T>(this SqlType<T> type) =>
        type.Descriptor.Facets.Precision ?? 0;

    /// <summary>Whether this SQL type has an explicit precision facet.</summary>
    public static bool PrecisionDefined<T>(this SqlType<T> type) =>
        type.HasPrecision() && type.Descriptor.Facets.Precision.HasValue;

    /// <summary>Reads the declared scale or zero if absent.</summary>
    public static int Scale<T>(this SqlType<T> type) =>
        type.Descriptor.Facets.Scale ?? 0;

    /// <summary>Whether this SQL type has an explicit scale facet.</summary>
    public static bool ScaleDefined<T>(this SqlType<T> type) =>
        type.HasScale() && type.Descriptor.Facets.Scale.HasValue;

    /// <summary>Gets the declared SQL nullability.</summary>
    public static SqlNullability Nullability<T>(this SqlType<T> type) =>
        type.Descriptor.Nullability;

    /// <summary>Returns whether the database representation can admit NULL.</summary>
    public static bool Nullable<T>(this SqlType<T> type) =>
        type.Descriptor.Nullability != SqlNullability.NonNull;

}

public static partial class DataTypeOperations
{
    /// <summary>Returns a SQL type with the specified length, retaining the original value ownership policy.</summary>
    public static SqlType<T> Length<T>(this SqlType<T> type, int length)
    {
        if (!type.HasLength()) throw SqlSemanticBuilder.UnsupportedType("DataType.Length");
        return WithFacets(type, type.Descriptor.Facets with { Length = length });
    }

    /// <summary>Returns a SQL type with declared fractional or numeric precision.</summary>
    public static SqlType<T> Precision<T>(this SqlType<T> type, int precision)
    {
        if (!type.HasPrecision()) throw SqlSemanticBuilder.UnsupportedType("DataType.Precision");
        return WithFacets(type, type.Descriptor.Facets with { Precision = precision });
    }

    /// <summary>Returns a decimal SQL type with the declared precision and scale.</summary>
    public static SqlType<T> Precision<T>(this SqlType<T> type, int precision, int scale)
    {
        if (!type.HasScale()) throw SqlSemanticBuilder.UnsupportedType("DataType.PrecisionScale");
        return WithFacets(type, type.Descriptor.Facets with { Precision = precision, Scale = scale });
    }

    /// <summary>Returns a decimal SQL type with the declared scale.</summary>
    public static SqlType<T> Scale<T>(this SqlType<T> type, int scale)
    {
        if (!type.HasScale()) throw SqlSemanticBuilder.UnsupportedType("DataType.Scale");
        return WithFacets(type, type.Descriptor.Facets with { Scale = scale });
    }

    private static SqlType<T> WithFacets<T>(SqlType<T> type, TypeFacets facets) =>
        SqlTypes.Define(type.Descriptor with { Facets = facets }, type);
}
