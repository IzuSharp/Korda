namespace Korda.Orm;

internal static class MariaJsonTemporalWriter
{
    // JSON_TABLE can report a warning and return a valid-looking truncated prefix, midnight or a zero date.
    // Validate the complete JSON string and its converted calendar/time components before selecting a typed result.
    private const string Date = "(?:[0-9]{2}(?:[0-9]{2})?[-./][0-9]{1,2}[-./][0-9]{1,2}|[0-9]{6}(?:[0-9]{2})?)";
    private const string Hour = "(?:[01]?[0-9]|2[0-3])";
    private const string Minute = "[0-5]?[0-9]";
    private const string CompactClock = "(?:(?:[01][0-9]|2[0-3]|[0-9])?[0-5][0-9][0-5][0-9]|[0-5]?[0-9][0-5][0-9]|[0-5]?[0-9])";
    private const string Clock = "(?:" + Hour + ":" + Minute + "(?::" + Minute + ")?|" + CompactClock + ")(?:[.][0-9]+)?";
    private const string Separator = "(?: +|T)";
    private const string DateTime = "(?:" + Date + "(?:" + Separator + Clock + ")?|[0-9]{12}(?:[0-9]{2})?(?:[.][0-9]+)?)";

    internal static void Write(JsonConstructionNode node, SqlNode document, string path, string store, ISqlWriter writer)
    {
        string alias = MariaJsonScalarScope.Prefix(node, writer, UnsupportedDefault) + "j";
        string? onEmpty = Outcome(node.OnEmpty);
        string? onError = Outcome(node.OnError);
        string val = alias + ".w";
        string text = alias + ".t";
        bool time = store == "TIME(6)";
        string lexical = time ? "(?:" + Clock + "|" + Date + Separator + Clock + ")" : DateTime;
        string invalid = "JSON_TYPE(" + alias + ".v)<>'STRING' OR " + val + " IS NULL OR NOT (BINARY " +
            text + " REGEXP BINARY '^[[:space:]]*" + lexical + "[[:space:]]*$')";
        if (time)
        {
            invalid += " OR " + val + "<CAST('00:00:00' AS TIME(6)) OR " + val + ">=CAST('24:00:00' AS TIME(6))";
            invalid += " OR (BINARY " + text + " REGEXP BINARY '^[[:space:]]*" + Date + Separator + "' AND (" +
                alias + ".stamp IS NULL OR " + InvalidDate(alias + ".stamp") + "))";
        }
        else
        {
            invalid += " OR " + InvalidDate(val);
            if (store == "DATETIME(6)") invalid += " OR " + val + ">CAST('" + MySqlJsonTemporal.LastTimestampText + "' AS DATETIME(6))";
        }
        writer.Write("(SELECT CAST(CASE WHEN " + alias + ".present=0 THEN ");
        WriteOutcome(onEmpty, node.OnEmpty);
        writer.Write(" WHEN " + alias + ".v IS NULL OR JSON_TYPE(" + alias + ".v)='NULL' THEN NULL WHEN " + invalid + " THEN ");
        WriteOutcome(onError, node.OnError);
        writer.Write(" ELSE " + val + " END AS " + store + ") FROM JSON_TABLE(");
        writer.Visit(document, 0);
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH '" + path + "', v JSON PATH '" + path +
            "' NULL ON EMPTY NULL ON ERROR, t LONGTEXT PATH '" + path + "' NULL ON EMPTY NULL ON ERROR, w " +
            store + " PATH '" + path + "' NULL ON EMPTY NULL ON ERROR" +
            (time ? ", stamp DATETIME(6) PATH '" + path + "' NULL ON EMPTY NULL ON ERROR" : "") + ")) AS " + alias + ")");

        string? Outcome(DocumentOutcome outcome) => outcome.Policy switch
        {
            DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
            DocumentOnOutcome.Error => "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + alias + ".present>=0)",
            DocumentOnOutcome.Value when outcome.DefaultValue is ParameterNode or ColumnNode => null,
            DocumentOnOutcome.Value when outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
            DocumentOnOutcome.Value when MySqlJsonTemporal.Literal(outcome.DefaultValue, store) is { } literal => "'" + literal + "'",
            _ => throw UnsupportedDefault()
        };

        void WriteOutcome(string? sql, DocumentOutcome outcome)
        {
            if (sql is not null) { writer.Write(sql); return; }
            writer.Write("CAST(");
            writer.Visit(outcome.DefaultValue!, 0);
            writer.Write(" AS " + store + ")");
        }
    }

    private static string InvalidDate(string value) => "YEAR(" + value + ")<1000 OR MONTH(" + value + ")=0 OR DAY(" + value +
        ")=0 OR LAST_DAY(" + value + ") IS NULL OR DAY(" + value + ")>DAY(LAST_DAY(" + value + "))";

    private static KordaOrmException UnsupportedDefault() => new("KORM-DIALECT-001", "document.maria.json-value.temporal-default",
        "A temporal outcome requires a typed literal inside the provider domain, a parameter, or a qualified outer column.");
}
