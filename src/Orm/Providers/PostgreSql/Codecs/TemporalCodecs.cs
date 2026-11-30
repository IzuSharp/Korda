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
            v => new(0, v.Days, (v.Ticks % TimeSpan.TicksPerDay) / 10), v => v.Months != 0 ? throw new FormatException() :
                TimeSpan.FromTicks(checked(v.Days * TimeSpan.TicksPerDay + v.Time * 10)), "postgresql.interval-day-second.exact.v1");
    }
}
