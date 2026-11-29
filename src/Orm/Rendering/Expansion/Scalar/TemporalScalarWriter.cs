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
            // These constructors already carry a value of the requested SQL identity.
            case FunctionId.Date or FunctionId.LocalDate or FunctionId.Time or FunctionId.LocalTime
                or FunctionId.Timestamp or FunctionId.LocalDateTime or FunctionId.Instant:
                Argument();
                return true;
            case FunctionId.CurrentLocalDate:
                Text("CURRENT_DATE");
                return true;
            case FunctionId.CurrentLocalTime or FunctionId.CurrentTime:
                Text(postgres ? "LOCALTIME" : "CURRENT_TIME");
                return true;
            case FunctionId.Now or FunctionId.CurrentTimestamp or FunctionId.CurrentLocalDateTime:
                Text(postgres ? "LOCALTIMESTAMP" : "CURRENT_TIMESTAMP");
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
                Wrap("CAST(", mysql ? " AS CHAR)" : " AS TEXT)");
                return true;
            case FunctionId.ToChar when postgres:
                Text("TO_CHAR("); Argument(); Text(", "); Argument(1); Text(")");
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
                else if (mysql) Wrap("((YEAR(", ") " + start + ") DIV " + divisor + " " + delta + ")");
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
