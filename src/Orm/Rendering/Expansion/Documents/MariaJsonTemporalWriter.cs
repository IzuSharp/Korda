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

    internal const string DateInputPattern = "^[[:space:]]*" + DateTime + "[[:space:]]*$";

    internal static void Write(JsonConstructionNode node, SqlNode document, string path, string store, ISqlWriter writer,
        MySqlJsonSelection? chain = null)
    {
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, UnsupportedDefault);
        string alias = prefix + "j";
        bool mariaColumn = chain is not null && document is ColumnNode;
        string present = mariaColumn ? prefix + "status.present" : alias + ".present";
        string? onEmpty = Outcome(node.OnEmpty);
        string? onError = Outcome(node.OnError);
        string val = alias + ".w";
        string text = alias + ".t";
        bool time = MySqlJsonTemporal.IsTime(store);
        string? wide = MySqlJsonTemporal.WiderTemporal(store);
        string lexical = time ? "(?:" + Clock + "|" + Date + Separator + Clock + ")" : DateTime;
        string invalid = "JSON_TYPE(" + alias + ".v)<>'STRING' OR " + val + " IS NULL OR NOT (BINARY " +
            text + " REGEXP BINARY '^[[:space:]]*" + lexical + "[[:space:]]*$')";
        invalid += " OR " + MySqlJsonTemporal.InvalidResult(val, store);
        if (wide is not null)
            invalid += " OR " + alias + ".full_value IS NULL OR " + MySqlJsonTemporal.InvalidResult(alias + ".full_value", store);
        if (time)
            invalid += " OR (BINARY " + text + " REGEXP BINARY '^[[:space:]]*" + Date + Separator + "' AND (" +
                alias + ".stamp IS NULL OR " + MySqlJsonTemporal.InvalidDate(alias + ".stamp") + "))";
        writer.Write("(SELECT CAST(CASE WHEN " + present + "=0 THEN ");
        MySqlJsonOutcome.WriteOutcome(writer, onEmpty, node.OnEmpty, store);
        if (mariaColumn)
        {
            writer.Write(" WHEN " + present + "<>1 THEN ");
            MySqlJsonOutcome.WriteOutcome(writer, onError, node.OnError, store);
        }
        writer.Write(" WHEN " + alias + ".v IS NULL OR JSON_TYPE(" + alias + ".v)='NULL' THEN NULL WHEN " + invalid + " THEN ");
        MySqlJsonOutcome.WriteOutcome(writer, onError, node.OnError, store);
        writer.Write(" ELSE " + val + " END AS " + store + ") FROM ");
        string columns = ", t LONGTEXT PATH '" + path + "' NULL ON EMPTY NULL ON ERROR, w " +
            store + " PATH '" + path + "' NULL ON EMPTY NULL ON ERROR" +
            (wide is null ? "" : ", full_value " + wide + " PATH '" + path + "' NULL ON EMPTY NULL ON ERROR") +
            (time ? ", stamp DATETIME(6) PATH '" + path + "' NULL ON EMPTY NULL ON ERROR" : "");
        if (chain is not null)
            chain.WriteMariaScalarSources(document, prefix, columns, writer);
        else
        {
            writer.Write("JSON_TABLE(");
            writer.Visit(document, 0);
            writer.Write(", '$' COLUMNS(present INT EXISTS PATH '" + path + "', v JSON PATH '" + path +
                "' NULL ON EMPTY NULL ON ERROR" + columns + ")) AS " + alias);
        }
        writer.Write(")");

        string? Outcome(DocumentOutcome outcome) => outcome.Policy == DocumentOnOutcome.Error
            ? "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + present + " IS NOT NULL)"
            : MySqlJsonOutcome.Fallback(outcome, store, UnsupportedDefault);
    }

    private static KordaOrmException UnsupportedDefault() => new("KORM-DIALECT-001", "document.maria.json-value.temporal-default",
        "A temporal outcome requires a typed literal inside the provider domain, a parameter, or a qualified outer column.");
}
