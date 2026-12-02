namespace Korda.Orm;

internal static class TemporalScalarWriter
{
    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        var family = writer.Profile.Family;
        bool postgres = family == DatabaseFamily.PostgreSql;
        bool sqlite = family == DatabaseFamily.Sqlite;
        bool mysql = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        void Text(string sql) => writer.Write(sql);
        void Argument(int i = 0) => writer.Visit(node.Arguments[i], 0);
        void Wrap(string before, string after)
        {
            Text(before); Argument(); Text(after);
        }

        switch (node.Function)
        {
            // In the MySQL text protocol an isolated DATE parameter may expose DATETIME, and
            // a reused prepared marker can retain an unrelated temporal type. Declare the parser output.
            case FunctionId.Date or FunctionId.LocalDate or FunctionId.Time or FunctionId.LocalTime
                when mysql && node.Arguments is [ParameterNode]:
                Wrap("CAST(", node.Function is FunctionId.Date or FunctionId.LocalDate ? " AS DATE)" : " AS TIME(6))");
                return true;
            case FunctionId.Instant when mysql && node.Arguments is [ParameterNode]:
                Wrap("CAST(", " AS DATETIME(6))");
                return true;
            case FunctionId.Date or FunctionId.LocalDate or FunctionId.Time or FunctionId.LocalTime
                or FunctionId.Timestamp or FunctionId.LocalDateTime or FunctionId.Instant:
                Argument();
                return true;
            case FunctionId.CurrentLocalDate:
                Text("CURRENT_DATE");
                return true;
            case FunctionId.CurrentLocalTime or FunctionId.CurrentTime:
                Text(postgres ? "LOCALTIME" : sqlite ? "STRFTIME('%H:%M:%S.000000','now')" : "CURRENT_TIME");
                return true;
            case FunctionId.Now or FunctionId.CurrentTimestamp or FunctionId.CurrentLocalDateTime:
                Text(family switch
                {
                    DatabaseFamily.PostgreSql => "LOCALTIMESTAMP",
                    DatabaseFamily.Sqlite => "STRFTIME('%Y-%m-%dT%H:%M:%S.000000','now')",
                    DatabaseFamily.MariaDb => "CAST(CURRENT_TIMESTAMP AS DATETIME)",
                    _ => "CURRENT_TIMESTAMP"
                });
                return true;
            case FunctionId.OffsetTime or FunctionId.CurrentOffsetTime:
                if (!postgres || writer.Profile.MinimumVersion.Major != 18 || node.ResultType.Facets.Precision > 6)
                    throw OffsetTimeUnavailable(writer.Profile);
                string operation = node.Function == FunctionId.OffsetTime ? "scalar.offsetTime" : "scalar.currentOffsetTime";
                var row = writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(operation, operation);
                if (row is not { State: SqlCapabilityState.Native } || !row.RequiredCodecIds.Contains("postgresql.timetz.exact.v1"))
                    throw OffsetTimeUnavailable(writer.Profile);
                if (node.Function == FunctionId.CurrentOffsetTime) Text("CURRENT_TIME");
                else Argument();
                return true;
            case FunctionId.ToDate or FunctionId.ToLocalDate when postgres:
                Text("TO_DATE("); Argument(); Text(", "); Argument(1); Text(")");
                return true;
            case FunctionId.ToTimestamp or FunctionId.ToLocalDateTime when postgres:
                Text("CAST(TO_TIMESTAMP("); Argument(); Text(", "); Argument(1); Text(") AS TIMESTAMP)");
                return true;
            case FunctionId.ToChar when node.Arguments.Length == 1:
                if (mysql) Wrap("CAST(CAST(", " AS DATE) AS CHAR)");
                else Wrap("CAST(", " AS TEXT)");
                return true;
            case FunctionId.ToChar when postgres:
                Text("TO_CHAR("); Argument(); Text(", "); Argument(1); Text(")");
                return true;
            case FunctionId.CurrentInstant or FunctionId.CurrentOffsetDateTime or FunctionId.OffsetDateTime when sqlite:
                string sqliteOperation = node.Function switch
                {
                    FunctionId.OffsetDateTime => "scalar.offsetDateTime",
                    FunctionId.CurrentOffsetDateTime => "scalar.currentOffsetDateTime",
                    _ => "scalar.currentInstant"
                };
                if (writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(sqliteOperation, sqliteOperation)
                    is not { State: SqlCapabilityState.Native or SqlCapabilityState.Emulated })
                    throw ExpansionSelect.Unsupported(writer.Profile, "sqlite.instant.utc-text");
                // Both zero-argument clocks use the whole-second UTC statement clock.
                // A supplied instant already uses the provider's canonical UTC TEXT representation.
                if (node.Function == FunctionId.OffsetDateTime) Argument();
                else Text("(REPLACE(CURRENT_TIMESTAMP, ' ', 'T') || '.000000Z')");
                return true;
            case FunctionId.CurrentInstant or FunctionId.CurrentOffsetDateTime or FunctionId.OffsetDateTime when mysql:
                string instantId = node.Function switch
                {
                    FunctionId.OffsetDateTime => "scalar.offsetDateTime",
                    FunctionId.CurrentOffsetDateTime => "scalar.currentOffsetDateTime",
                    _ => "scalar.currentInstant"
                };
                var instant = writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(instantId, instantId);
                if (writer.Profile.Settings.GetValueOrDefault("time_zone") != "+00:00" ||
                    instant is not { State: SqlCapabilityState.Emulated } || !instant.RequiredCodecIds.Contains("clock.utc-datetime"))
                    throw ExpansionSelect.Unsupported(writer.Profile, "clock.utc-datetime");
                if (node.Function == FunctionId.OffsetDateTime) Wrap("CAST(", " AS DATETIME(6))");
                // jOOQ's zero-argument clocks use the server's default whole-second precision.
                else Text("UTC_TIMESTAMP()");
                return true;
            case FunctionId.CurrentInstant when postgres:
                Text("CURRENT_TIMESTAMP");
                return true;
            case FunctionId.DateDiff or FunctionId.LocalDateDiff:
                if (sqlite)
                {
                    Text("CAST(JULIANDAY("); Argument(); Text(") - JULIANDAY("); Argument(1); Text(") AS INTEGER)");
                }
                else if (postgres)
                {
                    Text("("); Argument(); Text(" - "); Argument(1); Text(")");
                }
                else if (mysql)
                {
                    Text("DATEDIFF("); Argument(); Text(", "); Argument(1); Text(")");
                }
                else return false;
                return true;
            case FunctionId.Epoch when postgres:
                Wrap("CAST(EXTRACT(EPOCH FROM CAST(", " AS TIMESTAMP)) AS INTEGER)");
                return true;
            case FunctionId.Epoch when sqlite:
                Text("(WITH epoch_value(n) AS MATERIALIZED (SELECT UNIXEPOCH("); Argument();
                Text(")) SELECT CASE WHEN n IS NULL OR n BETWEEN -2147483648 AND 2147483647 THEN n ELSE ABS(-9223372036854775808) END FROM epoch_value)");
                return true;
            case FunctionId.Microsecond or FunctionId.Millisecond when postgres:
                string fractionUnit = node.Function == FunctionId.Microsecond ? "MICROSECONDS" : "MILLISECONDS";
                Wrap("CAST(TRUNC(EXTRACT(" + fractionUnit + " FROM ", ")) AS INTEGER)");
                return true;
            case FunctionId.Microsecond when mysql:
                Wrap("MICROSECOND(", ")");
                return true;
            case FunctionId.Timezone or FunctionId.TimezoneHour or FunctionId.TimezoneMinute:
                string zone = node.Function switch { FunctionId.Timezone => "TIMEZONE", FunctionId.TimezoneHour => "TIMEZONE_HOUR", _ => "TIMEZONE_MINUTE" };
                string id = node.Function switch { FunctionId.Timezone => "scalar.timezone", FunctionId.TimezoneHour => "scalar.timezoneHour", _ => "scalar.timezoneMinute" };
                var input = SqlSemanticBuilder.RelationalFieldType(node.Arguments[0]);
                if (!postgres || writer.Profile.MinimumVersion.Major != 18 || input?.Id.Value != "timetz" || input.Facets.Precision > 6 ||
                    writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(id, id) is not { State: SqlCapabilityState.Native } zoneRow ||
                    !zoneRow.RequiredCodecIds.Contains("postgresql.timetz.exact.v1"))
                    throw OffsetTimeUnavailable(writer.Profile);
                Wrap("CAST(EXTRACT(" + zone + " FROM ", ") AS INTEGER)");
                return true;
            case FunctionId.CurrentOffsetDateTime or FunctionId.OffsetDateTime:
                string clockId = node.Function == FunctionId.CurrentOffsetDateTime ? "scalar.currentOffsetDateTime" : "scalar.offsetDateTime";
                if (!postgres || writer.Profile.MinimumVersion.Major != 18 ||
                    writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(clockId, clockId) is not { State: SqlCapabilityState.Native })
                    throw ExpansionSelect.Unsupported(writer.Profile, clockId);
                // PostgreSQL transmits timestamptz as an instant. Session TimeZone changes its text display only.
                if (node.Function == FunctionId.CurrentOffsetDateTime) Text("CURRENT_TIMESTAMP");
                else Argument();
                return true;
            case FunctionId.EpochLarge when postgres:
                Wrap("CAST(EXTRACT(EPOCH FROM CAST(", " AS TIMESTAMP)) AS BIGINT)");
                return true;
            case FunctionId.EpochLarge when sqlite:
                Wrap("UNIXEPOCH(", ")");
                return true;
            case FunctionId.Hour or FunctionId.Minute or FunctionId.Second:
                string part = node.Function switch { FunctionId.Hour => "HOUR", FunctionId.Minute => "MINUTE", _ => "SECOND" };
                if (sqlite)
                {
                    // SQLite date functions round sub-millisecond fractions before extraction.
                    // The canonical SQL time carrier starts with the invariant HH:mm:ss clock.
                    string fieldPosition = node.Function switch { FunctionId.Hour => "1", FunctionId.Minute => "4", _ => "7" };
                    Wrap("CAST(SUBSTR(", ", " + fieldPosition + ", 2) AS INTEGER)");
                }
                else if (postgres) Wrap("CAST(TRUNC(EXTRACT(" + part + " FROM ", ")) AS INTEGER)");
                else if (mysql) Wrap(part + "(", ")");
                else return false;
                return true;
            case FunctionId.DayOfWeek:
                if (postgres) Wrap("(CAST(EXTRACT(DOW FROM ", ") AS INTEGER) + 1)");
                else if (sqlite) Wrap("(CAST(STRFTIME('%w', ", ") AS INTEGER) + 1)");
                else if (mysql) Wrap("DAYOFWEEK(", ")");
                else return false;
                return true;
            case FunctionId.IsoDayOfWeek:
                if (postgres) Wrap("CAST(EXTRACT(ISODOW FROM ", ") AS INTEGER)");
                else if (sqlite) Wrap("((CAST(STRFTIME('%w', ", ") AS INTEGER) + 6) % 7 + 1)");
                else if (mysql) Wrap("(WEEKDAY(", ") + 1)");
                else return false;
                return true;
            case FunctionId.DayOfYear:
                if (postgres) Wrap("CAST(EXTRACT(DOY FROM ", ") AS INTEGER)");
                else if (sqlite) Wrap("CAST(STRFTIME('%j', ", ") AS INTEGER)");
                else if (mysql) Wrap("DAYOFYEAR(", ")");
                else return false;
                return true;
            case FunctionId.Week:
                if (postgres) Wrap("CAST(EXTRACT(WEEK FROM ", ") AS INTEGER)");
                else if (sqlite) Wrap("((CAST(STRFTIME('%j', DATE(", ", '-3 days', 'weekday 4')) AS INTEGER) - 1) / 7 + 1)");
                else if (mysql) Wrap("WEEK(", ", 3)");
                else return false;
                return true;
            case FunctionId.Quarter or FunctionId.Century or FunctionId.Millennium or FunctionId.Decade:
                var (unit, divisor, start, delta) = node.Function switch
                {
                    FunctionId.Quarter => ("QUARTER", "3", "- 1", "+ 1"),
                    FunctionId.Century => ("CENTURY", "100", "- 1", "+ 1"),
                    FunctionId.Millennium => ("MILLENNIUM", "1000", "- 1", "+ 1"),
                    _ => ("DECADE", "10", "", "")
                };
                if (postgres) Wrap("CAST(EXTRACT(" + unit + " FROM ", ") AS INTEGER)");
                else if (mysql && node.Function == FunctionId.Quarter) Wrap("QUARTER(", ")");
                else if (sqlite)
                {
                    string format = node.Function == FunctionId.Quarter ? "%m" : "%Y";
                    Wrap("((CAST(STRFTIME('" + format + "', ", ") AS INTEGER) " + start + ") / " + divisor + " " + delta + ")");
                }
                else if (mysql)
                {
                    // YEAR is unsigned on MySQL. Expose signed integer metadata for the checked Int32 projection.
                    Wrap("((CAST(YEAR(", ") AS SIGNED) " + start + ") DIV " + divisor + " " + delta + ")");
                }
                else return false;
                return true;
            default:
                return false;
        }
    }

    private static KordaOrmException OffsetTimeUnavailable(SqlProfile profile) =>
        new("KORM-DIALECT-001", "OffsetTime", "The selected profile requires an exact PostgreSQL 18 timetz codec and precision at most six.")
            { Profile = profile };
}
