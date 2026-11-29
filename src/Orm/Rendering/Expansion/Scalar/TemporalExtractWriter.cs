using System.Globalization;

namespace Korda.Orm;

internal static class TemporalExtractWriter
{
    internal static void Write(FunctionNode node, ISqlWriter writer)
    {
        if (node.Arguments is not [var value, LiteralNode { Value: TypedLiteral.IntegerValue selector, Type: var selectorType }] ||
            selectorType != SqlTypes.Int32.Descriptor || selector.Value is < 0 or > (int)SqlDatePart.TimezoneMinute ||
            SqlSemanticBuilder.RelationalFieldType(value) is not { } input)
            throw new KordaOrmException("KORM-QUERY-002", "Extract", "Expected one typed temporal child and one structural unit.");
        var part = (SqlDatePart)selector.Value;
        string id = node.Function == FunctionId.ExtractLarge ? "temporal.extractLarge" : "temporal.extract";
        var family = writer.Profile.Family;
        bool pg = family == DatabaseFamily.PostgreSql;
        bool sqlite = family == DatabaseFamily.Sqlite;
        if (input.Id.Value == "timetz")
        {
            if (!pg || writer.Profile.MinimumVersion.Major != 18 || input.Facets.Precision > 6 ||
                writer.Profile.Rules?.DescribeCapabilities(writer.Profile).Require(id, id + ".timetz") is not { } row ||
                row.State is not (SqlCapabilityState.Native or SqlCapabilityState.Emulated) || !row.RequiredCodecIds.Contains("postgresql.timetz.exact.v1"))
                throw Unsupported();
        }
        if (input.Id.Value == "timestamptz" && (!pg || !writer.Profile.Settings.TryGetValue("TimeZone", out var zone) || zone != "UTC"))
            throw Unsupported();
        bool integer = node.ResultType.Id.Value is "int16" or "int32" or "int64" or "uint64";
        string sqlType = NumberType(node.ResultType, family);
        string expression = pg ? PostgreSql(part) : sqlite ? Sqlite(part, input.Id.Value) : MySql(part, input.Id.Value);
        string rounded = integer ? pg ? $"TRUNC({expression})" : sqlite ? expression : $"TRUNCATE({expression}, 0)" : expression;
        string cast = $"CAST({rounded} AS {sqlType})";
        if (sqlite)
        {
            // Each expression occurs once regardless of field volatility. SQLite's INTEGER covers 64 bits.
            writer.Write("(WITH exv(v) AS MATERIALIZED (SELECT "); writer.Visit(value, 0);
            writer.Write("), exn(n) AS MATERIALIZED (SELECT " + cast + " FROM exv) SELECT ");
            writer.Write(node.ResultType.Id.Value switch
            {
                "int16" => "CASE WHEN n IS NULL OR n BETWEEN -32768 AND 32767 THEN n ELSE ABS(-9223372036854775808) END",
                "int32" => "CASE WHEN n IS NULL OR n BETWEEN -2147483648 AND 2147483647 THEN n ELSE ABS(-9223372036854775808) END",
                _ => "n"
            });
            writer.Write(" FROM exn)");
        }
        else if (!pg && node.ResultType.Id.Value is "int16" or "int32" or "uint64")
        {
            string bounds = node.ResultType.Id.Value switch
            {
                "int16" => "-32768 AND 32767", "int32" => "-2147483648 AND 2147483647", _ => "0 AND 18446744073709551615"
            };
            writer.Write("(SELECT CASE WHEN n IS NULL OR n BETWEEN " + bounds + " THEN CAST(n AS " + sqlType + ")");
            writer.Write(" ELSE (SELECT invalid_n FROM (SELECT CAST(NULL AS " + sqlType + ") AS invalid_n UNION ALL SELECT NULL) bad) END ");
            writer.Write("FROM (SELECT " + rounded + " AS n FROM (SELECT "); writer.Visit(value, 0);
            writer.Write(" AS v) exv LIMIT 1) exn)");
        }
        else
        {
            writer.Write("(SELECT " + cast + " FROM (SELECT "); writer.Visit(value, 0);
            writer.Write(" AS v) AS exv)");
        }
    }

    private static string PostgreSql(SqlDatePart part)
    {
        string unit = part switch
        {
            SqlDatePart.Year => "YEAR", SqlDatePart.Month => "MONTH", SqlDatePart.Day => "DAY", SqlDatePart.Hour => "HOUR",
            SqlDatePart.Minute => "MINUTE", SqlDatePart.Second => "SECOND", SqlDatePart.Millisecond => "MILLISECONDS",
            SqlDatePart.Microsecond => "MICROSECONDS", SqlDatePart.Epoch => "EPOCH", SqlDatePart.Quarter => "QUARTER",
            SqlDatePart.Week => "WEEK", SqlDatePart.DayOfYear => "DOY", SqlDatePart.DayOfWeek => "DOW",
            SqlDatePart.IsoDayOfWeek => "ISODOW", SqlDatePart.Century => "CENTURY", SqlDatePart.Decade => "DECADE",
            SqlDatePart.Millennium => "MILLENNIUM", SqlDatePart.Timezone => "TIMEZONE", SqlDatePart.TimezoneHour => "TIMEZONE_HOUR",
            SqlDatePart.TimezoneMinute => "TIMEZONE_MINUTE", _ => throw Unsupported()
        };
        string result = $"EXTRACT({unit} FROM v)";
        return part == SqlDatePart.DayOfWeek ? $"({result} + 1)" : result;
    }

    private static string Sqlite(SqlDatePart part, string type)
    {
        int start = type == "time" ? 1 : 12;
        return part switch
        {
            SqlDatePart.Year => "CAST(SUBSTR(v, 1, 4) AS INTEGER)", SqlDatePart.Month => "CAST(SUBSTR(v, 6, 2) AS INTEGER)",
            SqlDatePart.Day => "CAST(SUBSTR(v, 9, 2) AS INTEGER)",
            SqlDatePart.Hour => $"CAST(SUBSTR(v, {start}, 2) AS INTEGER)",
            SqlDatePart.Minute => $"CAST(SUBSTR(v, {start + 3}, 2) AS INTEGER)",
            SqlDatePart.Second => $"CAST(SUBSTR(v, {start + 6}, 2) AS INTEGER)",
            SqlDatePart.Quarter => "((CAST(SUBSTR(v, 6, 2) AS INTEGER) + 2) / 3)",
            SqlDatePart.Century => "((CAST(SUBSTR(v, 1, 4) AS INTEGER) + 99) / 100)",
            SqlDatePart.Millennium => "((CAST(SUBSTR(v, 1, 4) AS INTEGER) + 999) / 1000)",
            SqlDatePart.Decade => "(CAST(SUBSTR(v, 1, 4) AS INTEGER) / 10)",
            SqlDatePart.Week => "((CAST(STRFTIME('%j', DATE(SUBSTR(v, 1, 10), '-3 days', 'weekday 4')) AS INTEGER) - 1) / 7 + 1)",
            SqlDatePart.DayOfYear => "CAST(STRFTIME('%j', SUBSTR(v, 1, 10)) AS INTEGER)",
            SqlDatePart.DayOfWeek => "(CAST(STRFTIME('%w', SUBSTR(v, 1, 10)) AS INTEGER) + 1)",
            SqlDatePart.IsoDayOfWeek => "((CAST(STRFTIME('%w', SUBSTR(v, 1, 10)) AS INTEGER) + 6) % 7 + 1)",
            SqlDatePart.Epoch => "UNIXEPOCH(v)", _ => throw Unsupported()
        };
    }

    private static string MySql(SqlDatePart part, string type) => part switch
    {
        SqlDatePart.Year => "YEAR(v)", SqlDatePart.Month => "MONTH(v)", SqlDatePart.Day => "DAY(v)",
        SqlDatePart.Hour => "HOUR(v)", SqlDatePart.Minute => "MINUTE(v)", SqlDatePart.Second => "SECOND(v)",
        SqlDatePart.Microsecond => "MICROSECOND(v)", SqlDatePart.Quarter => "QUARTER(v)", SqlDatePart.Week => "WEEK(v, 3)",
        SqlDatePart.DayOfYear => "DAYOFYEAR(v)", SqlDatePart.DayOfWeek => "DAYOFWEEK(v)", SqlDatePart.IsoDayOfWeek => "(WEEKDAY(v) + 1)",
        SqlDatePart.Century => "((YEAR(v) + 99) DIV 100)", SqlDatePart.Millennium => "((YEAR(v) + 999) DIV 1000)",
        SqlDatePart.Decade => "(YEAR(v) DIV 10)", SqlDatePart.Epoch when type != "time" => "UNIX_TIMESTAMP(v)",
        _ => throw Unsupported()
    };

    private static string NumberType(SqlTypeDescriptor type, DatabaseFamily family)
    {
        bool pg = family == DatabaseFamily.PostgreSql, sqlite = family == DatabaseFamily.Sqlite;
        string precision = (type.Facets.Precision ?? 38).ToString(CultureInfo.InvariantCulture);
        string scale = (type.Facets.Scale ?? (type.Facets.Precision.HasValue ? 0 : 6)).ToString(CultureInfo.InvariantCulture);
        return type.Id.Value switch
        {
            "int16" => pg ? "SMALLINT" : sqlite ? "INTEGER" : "SIGNED",
            "int32" => pg || sqlite ? "INTEGER" : "SIGNED", "int64" => pg ? "BIGINT" : sqlite ? "INTEGER" : "SIGNED",
            "uint64" when !pg && !sqlite => "UNSIGNED",
            "float32" => pg || sqlite ? "REAL" : "FLOAT", "float64" => pg ? "DOUBLE PRECISION" : sqlite ? "REAL" : "DOUBLE",
            "decimal" when !sqlite => pg && type.Facets.Precision is null ? "NUMERIC" : $"DECIMAL({precision},{scale})",
            _ => throw Unsupported()
        };
    }

    private static KordaOrmException Unsupported() =>
        new("KORM-DIALECT-001", "Extract", "This date part, operand, numeric result or required codec is unavailable on the selected profile.");
}
