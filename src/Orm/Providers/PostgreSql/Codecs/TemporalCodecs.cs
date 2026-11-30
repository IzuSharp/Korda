using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private void RegisterTemporal()
    {
        Identity<DateOnly>("date", NpgsqlDbType.Date, "date");
        Identity<TimeOnly>("time", NpgsqlDbType.Time, "time");
        Identity<DateTime>("timestamp", NpgsqlDbType.Timestamp, "timestamp");
        Identity<DateTime>("timestamptz", NpgsqlDbType.TimestampTz, "timestamptz");
        Identity<DateTimeOffset>("timestamptz", NpgsqlDbType.TimestampTz, "timestamptz");
        Identity<SqlOffsetTime>("timetz", NpgsqlDbType.TimeTz, "timetz", "postgresql.timetz.exact.v1");
        Value<TimeSpan, NpgsqlInterval>("interval-day-second", NpgsqlDbType.Interval, "interval",
            v => new(0, v.Days, (v.Ticks % TimeSpan.TicksPerDay) / TimeSpan.TicksPerMicrosecond),
            ReadInterval, "postgresql.interval-day-second.exact.v1");
    }

    private static TimeSpan ReadInterval(NpgsqlInterval value)
    {
        if (value.Months != 0) throw new FormatException("Calendar months cannot be represented by a TimeSpan.");
        // PostgreSQL's signed days and microseconds can cancel even when either term exceeds Int64 ticks.
        var ticks = (Int128)value.Days * TimeSpan.TicksPerDay + (Int128)value.Time * TimeSpan.TicksPerMicrosecond;
        return TimeSpan.FromTicks(checked((long)ticks));
    }
}
