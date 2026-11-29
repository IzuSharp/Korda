namespace Korda.Orm;

internal static class TemporalPartWriter
{
    internal static bool TryWrite(FunctionNode node, ISqlWriter writer)
    {
        if (node.Function != FunctionId.Trunc || node.ResultType.Id.Value is not ("date" or "timestamp")) return false;
        if (node.Distinct || node.Arguments.Length != 2 || node.Arguments[1] is not LiteralNode
                { Value: TypedLiteral.IntegerValue unit, Type: var type } || type != SqlTypes.Int32.Descriptor ||
            unit.Value is < 0 or > 5 || !TemporalParts.Truncatable((SqlDatePart)unit.Value))
            throw new KordaOrmException("KORM-QUERY-002", "Trunc", "A fixed structural temporal unit is required.");
        var part = (SqlDatePart)unit.Value;
        bool date = node.ResultType.Id.Value == "date";
        if (date && part is SqlDatePart.Day or SqlDatePart.Hour or SqlDatePart.Minute or SqlDatePart.Second)
        {
            writer.Visit(node.Arguments[0], 0);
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
            suffix += " 00:00:00";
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
                writer.Write(", 1, " + characters + "), 'T', ' ') || '" + suffix + "')");
                return true;
            default:
                throw new KordaOrmException("KORM-DIALECT-001", "Trunc", "No temporal truncation grammar for the selected profile.");
        }
    }
}
