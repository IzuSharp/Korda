using System.Globalization;

namespace Korda.Orm;

internal static class MariaJsonNumberWriter
{
    internal static void Write(JsonConstructionNode node, SqlNode document, string sqlPath,
        JsonNumberTarget target, ISqlWriter writer)
    {
        string? empty = Outcome(node.OnEmpty, target);
        string? error = Outcome(node.OnError, target);
        writer.Write("(SELECT CAST(CASE WHEN j.present=0 THEN ");
        WriteOutcome(empty, node.OnEmpty, target, writer);
        writer.Write(" WHEN j.v IS NULL OR JSON_TYPE(j.v)='NULL' THEN NULL WHEN k.n IS NULL OR k.n NOT BETWEEN " +
            target.Minimum + " AND " + target.Maximum + " THEN ");
        WriteOutcome(error, node.OnError, target, writer);
        writer.Write(" ELSE k.n END AS " + target.Store + ") FROM JSON_TABLE(");
        writer.Visit(document, 0);
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH '" + sqlPath + "', v JSON PATH '" + sqlPath +
            "' NULL ON EMPTY NULL ON ERROR, t LONGTEXT PATH '" + sqlPath + "' NULL ON EMPTY NULL ON ERROR)) AS j");
        WriteNumber(target, writer);
    }

    private static void WriteNumber(JsonNumberTarget target, ISqlWriter writer)
    {
        // DECIMAL(65,0) truncates the mantissa before applying a large opposing exponent.
        // Keep all target digits and one rounding digit, then normalize the short coefficient before conversion.
        string retained = (target.Precision + 1).ToString(CultureInfo.InvariantCulture);
        int integerDigits = target.Precision - target.Scale;
        string highest = (integerDigits - 1).ToString(CultureInfo.InvariantCulture);
        string lowest = (-target.Scale - 1).ToString(CultureInfo.InvariantCulture);
        string overflowExponent = integerDigits.ToString(CultureInfo.InvariantCulture);
        string scale = target.Scale.ToString(CultureInfo.InvariantCulture);
        const string mantissa = "REGEXP_SUBSTR(j.t,'[0-9.]+')";
        const string digits = "REPLACE(" + mantissa + ",'.','')";
        const string exponent = "REGEXP_SUBSTR(j.t,'[eE][+-]?[0-9]+')";
        const string exponentDigits = "TRIM(LEADING '0' FROM REGEXP_SUBSTR(" + exponent + ",'[0-9]+'))";
        const string numeric = "^[[:space:]]*[+-]?([0-9]+([.][0-9]*)?|[.][0-9]+)([eE][+-]?[0-9]+)?[[:space:]]*$";
        // Clip exponent digits before the cast. Any 11-digit magnitude exceeds the largest possible document length.
        writer.Write(" CROSS JOIN JSON_TABLE(CASE WHEN JSON_TYPE(j.v) IN ('INTEGER','DOUBLE','STRING') " +
            "AND BINARY j.t REGEXP BINARY '" + numeric + "' THEN JSON_ARRAY(" +
            "LEFT(TRIM(LEADING '0' FROM " + digits + ")," + retained + "),CHAR_LENGTH(REGEXP_SUBSTR(" + mantissa + ",'^[0-9]+'))" +
            "-CHAR_LENGTH(REGEXP_SUBSTR(" + digits + ",'^0+'))-1," +
            "IF(" + exponent + " LIKE 'e-%' OR " + exponent + " LIKE 'E-%',-1,1)" +
            "*CAST(COALESCE(NULLIF(LEFT(" + exponentDigits + ",11),''),'0') AS SIGNED)," +
            "j.t REGEXP '^[[:space:]]*-') ELSE '[]' END, '$' COLUMNS(sig VARCHAR(" + retained + ") PATH '$[0]'," +
            " dot_pos BIGINT PATH '$[1]', exp10 BIGINT PATH '$[2]', neg INT PATH '$[3]')) AS s");
        writer.Write(" CROSS JOIN JSON_TABLE(CASE WHEN JSON_TYPE(j.v)='BOOLEAN' THEN j.v WHEN s.sig IS NULL THEN 'null'" +
            " WHEN s.sig='' OR s.dot_pos+s.exp10 < " + lowest + " THEN '0' WHEN s.dot_pos+s.exp10 > " + highest + " THEN '1e" + overflowExponent + "'" +
            " ELSE CONCAT(IF(s.neg,'-',''),LEFT(s.sig,1),'.',COALESCE(NULLIF(SUBSTRING(s.sig,2),''),'0')," +
            "'e',s.dot_pos+s.exp10) END, '$' COLUMNS(n DECIMAL(65," + scale + ") PATH '$' NULL ON ERROR)) AS k)");
    }

    private static void WriteOutcome(string? sql, DocumentOutcome outcome, JsonNumberTarget target, ISqlWriter writer)
    {
        if (sql is not null) { writer.Write(sql); return; }
        writer.Write("CAST(");
        writer.Visit(outcome.DefaultValue!, 0);
        writer.Write(" AS " + target.Store + ")");
    }

    private static string? Outcome(DocumentOutcome outcome, JsonNumberTarget target) => outcome.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE j.present>=0)",
        DocumentOnOutcome.Value when outcome.DefaultValue is ParameterNode => null,
        DocumentOnOutcome.Value when outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
        DocumentOnOutcome.Value when JsonNumberTarget.FixedValue(outcome, target.Store) is { } value => value,
        _ => throw new KordaOrmException("KORM-DIALECT-001",
            target.Store is "SIGNED" or "UNSIGNED" ? "document.maria.json-value.integer-default" : "document.maria.json-value.decimal-default",
            "The numeric outcome requires a literal or parameter of its declared type.")
    };
}
