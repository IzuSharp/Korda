using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonTemporal
{
    private static readonly DateTime LastTimestamp = new(9999, 12, 31, 23, 59, 59, 499, 999);
    internal static bool TimestampFits(DateTime value) => value.Year >= 1000 && value <= LastTimestamp;
    internal static string LastTimestampText => LastTimestamp.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture);

    internal static KordaOrmException MissingContext(ISqlWriter writer, bool query, string missing)
    {
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        string receiver = query ? "json-query" : "json-value";
        string variant = "mysql-family." + receiver + "." + missing;
        string reason = "document.mysql-family.json-path." + missing;
        if (capabilities.Find("document." + receiver, variant) is { State: SqlCapabilityState.Unsupported } selected &&
            selected.ReasonId == reason && capabilities.Find("document.returning", variant) is { State: SqlCapabilityState.Unsupported } result &&
            result.ReasonId == reason) return ExpansionSelect.Unsupported(profile, reason);
        return ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
    }

    internal static (string Value, string Invalid) RoundConstructed(string item, string store, int precision, bool utcInstant)
    {
        bool time = IsTime(store);
        int scale = 1;
        for (int i = precision; i < 6; i++) scale *= 10;
        int half = scale / 2;
        const string epoch = "CAST('1000-01-01' AS DATETIME(6))";
        // MySQL TIME_TO_SEC drops the fractional field while MariaDB keeps it.
        string micros = time ? $"TIMESTAMPDIFF(MICROSECOND,'2000-01-01',TIMESTAMP('2000-01-01',CAST({item} AS TIME(6))))" :
            $"TIMESTAMPDIFF(MICROSECOND,{epoch},CAST({item} AS DATETIME(6)))";
        // PostgreSQL rounds a timestamp tie away from its 2000 epoch. A SQL
        // clock always rounds a tie forward. Integer division keeps this
        // independent of either server's fractional-time rounding settings.
        string bias = time ? half.ToString(CultureInfo.InvariantCulture) :
            FormattableString.Invariant($"IF(LEFT({item},4)<'2000',{half - 1},{half})");
        string rounded = FormattableString.Invariant($"((({micros}+{bias}) DIV {scale})*{scale})");
        // The two drivers expose UTC instants through the common TIMESTAMP wire
        // interval. DATETIME retains a wider range for an ordinary local timestamp.
        var origin = new DateTime(1000, 1, 1);
        long minimum = utcInstant ? (DateTime.UnixEpoch.AddSeconds(1) - origin).Ticks / 10 : 0;
        var last = utcInstant ? new DateTime(2038, 1, 19, 3, 14, 7, 499, 999) : LastTimestamp;
        long maximum = time ? TimeSpan.TicksPerDay / 10 - 1 : (last - origin).Ticks / 10;
        string invalid = FormattableString.Invariant(
            $"{micros} IS NULL OR {micros} NOT BETWEEN {minimum} AND {maximum} OR {rounded} NOT BETWEEN {minimum} AND {maximum}");
        string value = time ? $"SEC_TO_TIME({rounded} * 0.000001)" : $"TIMESTAMPADD(MICROSECOND,{rounded},{epoch})";
        return (value, invalid);
    }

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
