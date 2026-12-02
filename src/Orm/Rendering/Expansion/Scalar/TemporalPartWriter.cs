namespace Korda.Orm;

internal static class TemporalPartWriter
{
    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        if (node.Function is FunctionId.CurrentTimestamp or FunctionId.CurrentLocalDateTime or FunctionId.Now && node.Arguments.Length == 1)
        {
            WriteClock(node, writer);
            return true;
        }
        if (node.Function is FunctionId.TimestampDiff or FunctionId.LocalDateTimeDiff && node.Arguments.Length == 2)
        {
            WriteDuration(node, writer);
            return true;
        }
        if (TemporalParts.IsDifference(node.Function) && node.Arguments.Length == 3)
        {
            WriteDifference(node, writer, RequireUnit(node));
            return true;
        }
        if (node.Arguments.Length == 2 && node.Function is FunctionId.TimestampAdd or FunctionId.TimestampSub or FunctionId.LocalDateTimeAdd or FunctionId.LocalDateTimeSub)
        {
            WriteShift(node, writer, SqlDatePart.Day);
            return true;
        }
        if (TemporalParts.IsShift(node.Function) && node.Arguments.Length == 3)
        {
            WriteShift(node, writer, RequireUnit(node));
            return true;
        }
        if (node.Function != FunctionId.Trunc || node.ResultType.Id.Value is not ("date" or "timestamp")) return false;
        if (node.Arguments.Length != 2)
            throw new KordaOrmException("KORM-QUERY-002", "Trunc", "A date and structural unit are required.");
        var part = RequireUnit(node);
        bool date = node.ResultType.Id.Value == "date";
        if (date && part is SqlDatePart.Day or SqlDatePart.Hour or SqlDatePart.Minute or SqlDatePart.Second)
        {
            // A text-protocol DateOnly parameter can otherwise be reported as a string result.
            bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            if (mysql) writer.Write("CAST(");
            writer.Visit(node.Arguments[0], 0);
            if (mysql) writer.Write(" AS DATE)");
            return true;
        }
        var (pg, numericFormat, characters, suffix) = part switch
        {
            SqlDatePart.Year => ("year", "%Y-01-01", "4", "-01-01"),
            SqlDatePart.Month => ("month", "%Y-%m-01", "7", "-01"),
            SqlDatePart.Day => ("day", "%Y-%m-%d", "10", ""),
            SqlDatePart.Hour => ("hour", "%Y-%m-%d %H:00:00", "13", ":00:00"),
            SqlDatePart.Minute => ("minute", "%Y-%m-%d %H:%i:00", "16", ":00"),
            SqlDatePart.Second => ("second", "%Y-%m-%d %H:%i:%s", "19", ""),
            _ => throw new InvalidOperationException()
        };
        if (!date && part is SqlDatePart.Year or SqlDatePart.Month or SqlDatePart.Day)
        {
            suffix += "T00:00:00";
            numericFormat += " 00:00:00";
        }
        switch (writer.Profile.Family)
        {
            case DatabaseFamily.PostgreSql:
                writer.Write("CAST(DATE_TRUNC('" + pg + "', CAST("); writer.Visit(node.Arguments[0], 0);
                writer.Write(date ? " AS TIMESTAMP)) AS DATE)" : " AS TIMESTAMP)) AS TIMESTAMP)");
                return true;
            case DatabaseFamily.MySql or DatabaseFamily.MariaDb:
                writer.Write("CAST(DATE_FORMAT("); writer.Visit(node.Arguments[0], 0);
                writer.Write(", '" + numericFormat + (date ? "') AS DATE)" : "') AS DATETIME(6))"));
                return true;
            case DatabaseFamily.Sqlite:
                // Use the invariant codec's clock digits. STRFTIME would round 23:59:59.999999 up to the next day.
                writer.Write("(REPLACE(SUBSTR("); writer.Visit(node.Arguments[0], 0);
                writer.Write(", 1, " + characters + "), ' ', 'T') || '" + suffix + (date ? "" : ".000000") + "')");
                return true;
            default:
                throw new KordaOrmException("KORM-DIALECT-001", "Trunc", "No temporal truncation grammar for the selected profile.");
        }
    }
    private static SqlDatePart RequireUnit(FunctionNode node)
    {
        if (node.Distinct || node.Arguments[^1] is not LiteralNode { Value: TypedLiteral.IntegerValue unit, Type: var type } ||
            type != SqlTypes.Int32.Descriptor || unit.Value is < 0 or > 5 || !TemporalParts.Truncatable((SqlDatePart)unit.Value))
            throw new KordaOrmException("KORM-QUERY-002", "TemporalUnit", "A structural temporal unit is required.");
        return (SqlDatePart)unit.Value;
    }

    private static void WriteClock(FunctionNode node, ISqlWriter writer)
    {
        if (writer.Profile.Family == DatabaseFamily.Sqlite)
        {
            // SQLite supplies whole seconds at every requested precision. Match its timestamp codec's fixed text shape.
            writer.Write("STRFTIME('%Y-%m-%dT%H:%M:%S.000000','now')");
            return;
        }
        bool pg = writer.Profile.Family == DatabaseFamily.PostgreSql;
        if (!pg && writer.Profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb))
            throw new KordaOrmException("KORM-DIALECT-001", "TemporalClock", "No clock grammar for this profile.");
        string clock = pg ? "LOCALTIMESTAMP" : "CURRENT_TIMESTAMP";
        if (node.Arguments[0] is LiteralNode { Value: TypedLiteral.IntegerValue { Value: >= 0 and <= 6 } n })
        {
            string precision = n.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string call = clock + "(" + precision + ")";
            // MariaDB exposes CURRENT_TIMESTAMP(p) as TIMESTAMP; the local clock declares DATETIME.
            writer.Write(writer.Profile.Family == DatabaseFamily.MariaDb ? "CAST(" + call + " AS DATETIME(" + precision + "))" : call);
            return;
        }
        // Native precision grammar accepts a constant. The simple CASE evaluates the
        // field once; the two-row scalar subquery raises a cardinality error for an invalid value.
        writer.Write("(CASE "); writer.Visit(node.Arguments[0], 0);
        for (int p = 0; p <= 6; p++)
        {
            string digit = p.ToString(System.Globalization.CultureInfo.InvariantCulture);
            writer.Write(" WHEN " + digit + " THEN " + clock + "(" + digit + ")");
        }
        writer.Write(pg
            ? " ELSE (SELECT v FROM (VALUES (CAST(NULL AS TIMESTAMP)), (NULL)) AS invalid_clock(v)) END)"
            : " ELSE (SELECT v FROM (SELECT CAST(NULL AS DATETIME(6)) AS v UNION ALL SELECT NULL) invalid_clock) END)");
    }

    private static void WriteDuration(FunctionNode node, ISqlWriter writer)
    {
        string operation = node.Function == FunctionId.TimestampDiff ? "duration.timestampDiff" : "duration.localDateTimeDiff";
        var family = writer.Profile.Family;
        string? codec = family switch
        {
            DatabaseFamily.PostgreSql when writer.Profile.MinimumVersion.Major == 18 => "postgresql.interval-day-second.exact.v1",
            DatabaseFamily.MySql when writer.Profile.MinimumVersion is { Major: 8, Minor: 4 } => "mysql.interval-day-second.micros.v1",
            DatabaseFamily.MariaDb when writer.Profile.MinimumVersion is { Major: 11, Minor: 8 } => "mariadb.interval-day-second.micros.v1",
            DatabaseFamily.Sqlite when writer.Profile.MinimumVersion is { Major: 3, Minor: 45 } => "sqlite.interval-day-second.micros.v1",
            _ => null
        };
        var row = writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(operation, operation);
        if (codec is null || row?.State is not (SqlCapabilityState.Native or SqlCapabilityState.Emulated) ||
            !row.RequiredCodecIds.Contains(codec) || node.ResultType.Id.Value != "interval-day-second" || node.ResultType.Facets.Precision is < 0 or > 6)
            throw new KordaOrmException("KORM-DIALECT-001", operation, "An exact day-to-second result codec and supported precision are required.");
        switch (family)
        {
            case DatabaseFamily.PostgreSql:
                writer.Write("(CAST("); writer.Visit(node.Arguments[0], 0); writer.Write(" AS TIMESTAMP) - CAST(");
                writer.Visit(node.Arguments[1], 0); writer.Write(" AS TIMESTAMP))");
                break;
            case DatabaseFamily.MySql or DatabaseFamily.MariaDb:
                writer.Write("TIMESTAMPDIFF(MICROSECOND, "); writer.Visit(node.Arguments[1], 0); writer.Write(", ");
                writer.Visit(node.Arguments[0], 0); writer.Write(")");
                break;
            case DatabaseFamily.Sqlite:
                writer.Write("(WITH elapsed(a,b) AS MATERIALIZED (SELECT "); writer.Visit(node.Arguments[0], 0);
                writer.Write(", "); writer.Visit(node.Arguments[1], 0);
                writer.Write(") SELECT " + SqliteMicros("a") + " - " + SqliteMicros("b") + " FROM elapsed)");
                break;
        }
    }

    private static string SqliteMicros(string value) =>
        $"(UNIXEPOCH(SUBSTR({value}, 1, 19)) * 1000000 + CAST(SUBSTR(SUBSTR({value}, 21) || '000000', 1, 6) AS INTEGER))";

    private static void WriteDifference(FunctionNode node, ISqlWriter writer, SqlDatePart part)
    {
        bool sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        bool postgres = writer.Profile.Family == DatabaseFamily.PostgreSql;
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (!sqlite && !postgres && !mysql)
            throw new KordaOrmException("KORM-DIALECT-001", "TemporalDifference", "No grammar for the selected profile.");
        string Year(string v) => sqlite ? $"CAST(SUBSTR({v}, 1, 4) AS INTEGER)" : mysql ? $"CAST(YEAR({v}) AS SIGNED)" : $"EXTRACT(YEAR FROM {v})";
        string Month(string v) => sqlite ? $"CAST(SUBSTR({v}, 6, 2) AS INTEGER)" : mysql ? $"CAST(MONTH({v}) AS SIGNED)" : $"EXTRACT(MONTH FROM {v})";
        string value;
        if (part == SqlDatePart.Year) value = Year("e") + " - " + Year("s");
        else if (part == SqlDatePart.Month) value = $"(({Year("e")} - {Year("s")}) * 12 + {Month("e")} - {Month("s")})";
        else
        {
            var (unit, divisor) = part switch
            {
                SqlDatePart.Day => ("DAY", "86400"), SqlDatePart.Hour => ("HOUR", "3600"),
                SqlDatePart.Minute => ("MINUTE", "60"), SqlDatePart.Second => ("SECOND", "1"),
                _ => throw new InvalidOperationException()
            };
            if (sqlite) value = $"(({SqliteMicros("e")} - {SqliteMicros("s")}) / ({divisor} * 1000000))";
            else if (mysql) value = part == SqlDatePart.Day ? "DATEDIFF(e, s)" : $"TIMESTAMPDIFF({unit}, s, e)";
            else value = $"TRUNC(EXTRACT(EPOCH FROM (CAST(e AS TIMESTAMP) - CAST(s AS TIMESTAMP))) / {divisor})";
        }
        if (mysql) writer.Write("(SELECT CAST((" + value + ") AS SIGNED) FROM (SELECT ");
        else writer.Write("(WITH dd(s,e) AS MATERIALIZED (SELECT ");
        writer.Visit(node.Arguments[0], 0); writer.Write(mysql ? " AS s, " : ", ");
        writer.Visit(node.Arguments[1], 0);
        writer.Write(mysql ? " AS e LIMIT 1) AS dd)" : ") SELECT CAST((" + value + ") AS INTEGER) FROM dd)");
    }

    private static void WriteShift(FunctionNode node, ISqlWriter writer, SqlDatePart part)
    {
        bool add = node.Function is FunctionId.DateAdd or FunctionId.LocalDateAdd or FunctionId.TimestampAdd or FunctionId.LocalDateTimeAdd;
        bool date = node.ResultType.Id.Value == "date";
        var unit = part switch
        {
            SqlDatePart.Year => "YEAR", SqlDatePart.Month => "MONTH", SqlDatePart.Day => "DAY",
            SqlDatePart.Hour => "HOUR", SqlDatePart.Minute => "MINUTE", SqlDatePart.Second => "SECOND",
            _ => throw new InvalidOperationException()
        };
        if (writer.Profile.Family == DatabaseFamily.PostgreSql)
        {
            writer.Write("CAST(("); writer.Visit(node.Arguments[0], 0); writer.Write(add ? " + " : " - ");
            writer.Visit(node.Arguments[1], 0); writer.Write(" * INTERVAL '1 " + unit + "')");
            writer.Write(date ? " AS DATE)" : " AS TIMESTAMP)");
        }
        else if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            writer.Write(add ? "CAST(DATE_ADD(" : "CAST(DATE_SUB("); writer.Visit(node.Arguments[0], 0);
            writer.Write(", INTERVAL "); writer.Visit(node.Arguments[1], 0); writer.Write(" " + unit);
            writer.Write(date ? ") AS DATE)" : ") AS DATETIME(6))");
        }
        else if (writer.Profile.Family == DatabaseFamily.Sqlite)
        {
            writer.Write("(WITH sh(v, n) AS MATERIALIZED (SELECT "); writer.Visit(node.Arguments[0], 0);
            writer.Write(add ? ", " : ", -("); writer.Visit(node.Arguments[1], 0); writer.Write(add ? ")" : "))");
            if (part is SqlDatePart.Month or SqlDatePart.Year)
            {
                writer.Write(", target(v, n, m) AS (SELECT v, n, DATE(SUBSTR(v, 1, 10), 'start of month', ((n");
                writer.Write(part == SqlDatePart.Year ? " * 12" : "");
                writer.Write(") || ' months')) FROM sh) SELECT CASE WHEN n IS NOT NULL THEN DATE(m, ((MIN(CAST(SUBSTR(v, 9, 2) AS INTEGER), CASE SUBSTR(m, 6, 2) WHEN '12' THEN 31 ELSE CAST(STRFTIME('%d', DATE(m, '+1 month', '-1 day')) AS INTEGER) END) - 1) || ' days'))");
                if (!date) writer.Write(" || 'T' || SUBSTR(v, 12)");
                writer.Write(" END FROM target)");
            }
            else if (date || part == SqlDatePart.Day)
            {
                writer.Write(" SELECT DATE(SUBSTR(v, 1, 10), n || ' " + unit + "s')");
                if (!date) writer.Write(" || 'T' || SUBSTR(v, 12)");
                writer.Write(" FROM sh)");
            }
            else
            {
                writer.Write(" SELECT REPLACE(DATETIME(SUBSTR(v, 1, 19), n || ' " + unit + "s'), ' ', 'T') || SUBSTR(v, 20) FROM sh)");
            }
        }
        else throw new KordaOrmException("KORM-DIALECT-001", "TemporalShift", "No grammar for the selected profile.");
    }

}
