using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonTemporal
{
    private static readonly DateTime LastTimestamp = new(9999, 12, 31, 23, 59, 59, 499, 999);
    internal static bool TimestampFits(DateTime value) => value.Year >= 1000 && value <= LastTimestamp;
    internal static string LastTimestampText => LastTimestamp.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture);

    internal static SqlTypeDescriptor? Optional(SqlTypeDescriptor required)
    {
        if (required == SqlTypes.Date.Descriptor) return SqlTypes.NullableDate.Descriptor;
        if (required.Facets.Precision is not (>= 0 and <= 6) || required.Facets != new TypeFacets(Precision: required.Facets.Precision))
            return null;
        if (required == (SqlTypes.Time.Descriptor with { Facets = required.Facets }))
            return SqlTypes.NullableTime.Descriptor with { Facets = required.Facets };
        if (required == (SqlTypes.Timestamp.Descriptor with { Facets = required.Facets }))
            return SqlTypes.NullableTimestamp.Descriptor with { Facets = required.Facets };
        return null;
    }

    internal static string? Store(SqlTypeDescriptor? type)
    {
        if (type == SqlTypes.NullableDate.Descriptor) return "DATE";
        if (type?.Facets.Precision is not int places || places is < 0 or > 6 || type.Facets != new TypeFacets(Precision: places)) return null;
        string precision = places.ToString(CultureInfo.InvariantCulture);
        if (type == (SqlTypes.NullableTime.Descriptor with { Facets = type.Facets })) return "TIME(" + precision + ")";
        if (type == (SqlTypes.NullableTimestamp.Descriptor with { Facets = type.Facets })) return "DATETIME(" + precision + ")";
        return null;
    }

    internal static bool IsTime(string store) => store.StartsWith("TIME(", StringComparison.Ordinal);

    internal static string? WiderTemporal(string store) =>
        IsTime(store) && store != "TIME(6)" ? "TIME(6)" :
        store.StartsWith("DATETIME(", StringComparison.Ordinal) && store != "DATETIME(6)" ? "DATETIME(6)" : null;

    internal static string InvalidResult(string value, string store)
    {
        if (IsTime(store))
            return value + "<CAST('00:00:00' AS TIME(6)) OR " + value + ">=CAST('24:00:00' AS TIME(6))";
        string invalid = InvalidDate(value);
        return store.StartsWith("DATETIME(", StringComparison.Ordinal) ? invalid + " OR " + value + ">CAST('" + LastTimestampText + "' AS DATETIME(6))" : invalid;
    }

    internal static string InvalidDate(string value) => "YEAR(" + value + ")<1000 OR MONTH(" + value + ")=0 OR DAY(" + value +
        ")=0 OR LAST_DAY(" + value + ") IS NULL OR DAY(" + value + ")>DAY(LAST_DAY(" + value + "))";

    internal static string? Literal(SqlNode? value, string store) => (store, value) switch
    {
        ("DATE", LiteralNode { Value: TypedLiteral.DateValue date }) when date.Value.Year >= 1000 =>
            date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        (_, LiteralNode { Value: TypedLiteral.TimeValue time }) when IsTime(store) && time.Value.Ticks % 10 == 0 =>
            time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
        (_, LiteralNode { Value: TypedLiteral.TimestampValue stamp }) when store.StartsWith("DATETIME(", StringComparison.Ordinal) &&
            stamp.Value.Kind == DateTimeKind.Unspecified &&
            TimestampFits(stamp.Value) && stamp.Value.Ticks % 10 == 0 =>
            stamp.Value.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
        _ => null
    };
}
