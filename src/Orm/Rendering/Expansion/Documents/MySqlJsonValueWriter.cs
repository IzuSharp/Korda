using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonValueWriter
{
    private static readonly DateTime LastLocalTimestamp = new(9999, 12, 31, 23, 59, 59, 499, 999);

    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.MinimumVersion < new Version(8, 4) || writer.Profile.MaximumExclusive > new Version(8, 5, 0, 0))
            throw Unsupported("document.mysql.json-value.version", "The supported MySQL JSON_VALUE profile is 8.4.");

        // A JSON null or SQL NULL can return SQL NULL even with ERROR on both exceptional outcomes.
        var type = node.Returning;
        bool single = type == SqlTypes.NullableFloat32.Descriptor;
        var narrow = JsonNumberTarget.NarrowInteger(type);
        string result = narrow?.Store ?? (type == SqlTypes.NullableInt64.Descriptor ? "SIGNED" :
            type == SqlTypes.NullableUInt64.Descriptor ? "UNSIGNED" :
            type == SqlTypes.NullableDate.Descriptor ? "DATE" :
            type == SqlTypes.NullableTime.Descriptor ? "TIME(6)" :
            type == SqlTypes.NullableTimestamp.Descriptor ? "DATETIME(6)" :
            single || type == SqlTypes.NullableFloat64.Descriptor ? "DOUBLE" :
            type?.Facets is { Precision: >= 1 and <= 28, Scale: not null, Domain: null, Length: null, ElementType: null } facets &&
                type == (SqlTypes.NullableDecimal.Descriptor with { Facets = facets })
                ? FormattableString.Invariant($"DECIMAL({facets.Precision},{facets.Scale})") :
            throw (type?.Id.Value switch
            {
                "decimal" => Unsupported("document.mysql.json-value.decimal-facets", "Native DECIMAL needs an explicit precision up to 28 and scale to retain the CLR decimal domain."),
                "date" or "time" or "timestamp" or "timestamptz" => Unsupported("document.mysql.json-value.temporal-domain", "The temporal target requires a supported nullable type and precision with a checked provider domain."),
                _ => Unsupported("document.mysql.json-value.returning", "JSON_VALUE requires a supported nullable result with its exact facets.")
            }));
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }])
            throw Unsupported("document.mysql.json-value.path", "MySQL requires a literal JSON_VALUE path during statement preparation.");

        // The frozen MySQL profile uses NO_BACKSLASH_ESCAPES. Preserve backslashes
        // in quoted JSON member names only when the physical SQL mode agrees.
        bool noBackslashEscapes = writer.Profile.Settings.TryGetValue("NO_BACKSLASH_ESCAPES", out var mode) && mode == "on";
        if (path.Value.IndexOf((char)0) >= 0 || (!noBackslashEscapes && path.Value.Contains((char)92)))
            throw Unsupported("document.mysql.json-value.path-spelling", "This path requires the declared NO_BACKSLASH_ESCAPES mode.");

        var onEmpty = Outcome(node.OnEmpty, result, type!);
        var onError = Outcome(node.OnError, result, type!);
        bool temporal = result is "DATE" or "TIME(6)" or "DATETIME(6)";
        if (narrow is { } integer)
        {
            string failure = node.OnError.Policy switch
            {
                DocumentOnOutcome.Error => "JSON_VALUE(JSON_ARRAY(j.v), '$' RETURNING " + result + " ERROR ON ERROR)",
                DocumentOnOutcome.Value => IntegerDefault(node.OnError, result),
                _ => "NULL"
            };
            writer.Write("(SELECT CAST(CASE WHEN j.v NOT BETWEEN " + integer.Minimum + " AND " + integer.Maximum +
                " THEN " + failure + " ELSE j.v END AS " + result + ") FROM (SELECT ");
        }
        else if (temporal)
        {
            // MySQL DATE can contain zero or incomplete dates, and TIME can contain a signed duration.
            // Inspect the native result once before exposing the provider's date and time-of-day domains.
            string invalid = result == "TIME(6)"
                ? "j.v<CAST('00:00:00' AS TIME(6)) OR j.v>=CAST('24:00:00' AS TIME(6))"
                : "YEAR(j.v)<1000 OR MONTH(j.v)=0 OR DAY(j.v)=0 OR LAST_DAY(j.v) IS NULL OR DAY(j.v)>DAY(LAST_DAY(j.v))";
            if (result == "DATETIME(6)")
                invalid += " OR j.v>CAST('" + TimestampText(LastLocalTimestamp) + "' AS DATETIME(6))";
            string failure = node.OnError.Policy switch
            {
                DocumentOnOutcome.Value when onError != "NULL" => "CAST('" + TemporalDefault(node.OnError, result) + "' AS " + result + ")",
                DocumentOnOutcome.Error => "JSON_VALUE(JSON_ARRAY(j.v), '$' RETURNING " + result + " ERROR ON ERROR)",
                _ => "NULL"
            };
            writer.Write("(SELECT CAST(CASE WHEN j.v IS NOT NULL AND (" + invalid + ") THEN " + failure +
                " ELSE j.v END AS " + result + ") FROM (SELECT ");
        }
        else if (single)
        {
            // Native RETURNING FLOAT produces zero on overflow even with DEFAULT ON ERROR.
            // Materialize one DOUBLE extraction before applying the requested FLOAT error policy.
            writer.Write("(SELECT CAST(CAST(");
            if (node.OnError.Policy == DocumentOnOutcome.Error)
                writer.Write("j.v");
            else
            {
                string overflow = node.OnError.Policy == DocumentOnOutcome.Value ? SingleDefault(node.OnError) : "NULL";
                writer.Write("CASE WHEN ABS(j.v) > 3.4028234663852886e38 THEN " + overflow + " ELSE j.v END");
            }
            // FLOAT text metadata loses low binary32 bits. The result reader checks the widened exact value.
            writer.Write(" AS FLOAT) AS DOUBLE) FROM (SELECT ");
        }
        string pathSql = "'" + path.Value.Replace("'", "''", StringComparison.Ordinal) + "'";
        string clauses = pathSql + " RETURNING " + result +
            (onEmpty.Length == 0 ? "" : " " + onEmpty + " ON EMPTY") +
            (onError.Length == 0 ? "" : " " + onError + " ON ERROR");
        if (result == "DOUBLE") WriteDouble(node.OnError, document, pathSql, clauses, writer);
        else
        {
            // PREPARE otherwise infers a generic document marker that JSON_VALUE rejects.
            writer.Write("JSON_VALUE(CAST(");
            writer.Visit(document, 0);
            writer.Write(" AS JSON), " + clauses + ")");
        }
        if (single || narrow.HasValue || temporal) writer.Write(" AS v LIMIT 1) AS j)");
    }

    private static void WriteDouble(DocumentOutcome outcome, SqlNode document, string path, string clauses, ISqlWriter writer)
    {
        // MySQL JSON_VALUE returns zero at the upper rounding midpoint, even with ERROR ON ERROR.
        // JSON_TABLE flags the conversion. Preserve the original policy for other inputs, including
        // missing members, multiple matches and invalid JSON in the original document cast.
        string error = outcome.Policy switch
        {
            DocumentOnOutcome.Error => "JSON_VALUE(JSON_QUOTE(CONCAT('1e999',LEFT(j.t,0))), '$' RETURNING DOUBLE ERROR ON ERROR)",
            DocumentOnOutcome.Value => JsonNumberTarget.FixedValue(outcome, "DOUBLE") ??
                throw Unsupported("document.mysql.json-value.default", "The floating-point outcome requires a finite literal."),
            _ => "NULL"
        };
        writer.Write("(SELECT CASE WHEN s.sig='' OR s.dot_pos+s.exp10 < -324 THEN IF(s.neg,-0e0,0e0) WHEN " +
            JsonNumberDigits.OverflowsDouble("") + " THEN " + error + " ELSE JSON_VALUE(d.doc, " + clauses +
            ") END FROM (SELECT CAST(");
        writer.Visit(document, 0);
        writer.Write(" AS JSON) AS doc LIMIT 1) AS d CROSS JOIN JSON_TABLE(d.doc, '$' COLUMNS(v JSON PATH " + path +
            " NULL ON EMPTY NULL ON ERROR, t LONGTEXT PATH " + path + " NULL ON EMPTY NULL ON ERROR, w DOUBLE PATH " + path +
            " NULL ON EMPTY NULL ON ERROR)) AS j");
        JsonNumberDigits.Write("", 309, writer, "j.w IS NULL AND JSON_TYPE(j.v)='STRING'");
        writer.Write(")");
    }

    private static string IntegerDefault(DocumentOutcome outcome, string store) =>
        JsonNumberTarget.FixedValue(outcome, store) ??
        throw Unsupported("document.mysql.json-value.default", "The integer outcome requires a fixed literal of its declared type.");

    private static string Outcome(DocumentOutcome outcome, string result, SqlTypeDescriptor type) => outcome.Policy switch
    {
        DocumentOnOutcome.Default => "",
        DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.Value when result is "DATE" or "TIME(6)" or "DATETIME(6)" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
        DocumentOnOutcome.Value when result is "DATE" or "TIME(6)" or "DATETIME(6)" => "DEFAULT '" + TemporalDefault(outcome, result) + "'",
        DocumentOnOutcome.Value when type == SqlTypes.NullableFloat32.Descriptor =>
            "DEFAULT '" + SingleDefault(outcome) + "'",
        DocumentOnOutcome.Value when result is "SIGNED" or "UNSIGNED" => "DEFAULT '" + IntegerDefault(outcome, result) + "'",
        DocumentOnOutcome.Value when result == "DOUBLE" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.DoubleValue number } && double.IsFinite(number.Value) =>
            "DEFAULT '" + number.Value.ToString("R", CultureInfo.InvariantCulture) + "'",
        DocumentOnOutcome.Value when type.Id.Value == "decimal" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.DecimalValue number } =>
            "DEFAULT '" + number.Value.ToString(CultureInfo.InvariantCulture) + "'",
        _ => throw Unsupported("document.mysql.json-value.default", "MySQL requires a finite fixed literal of the declared JSON_VALUE return type.")
    };

    private static string TemporalDefault(DocumentOutcome outcome, string store) => (store, outcome.DefaultValue) switch
    {
        ("DATE", LiteralNode { Value: TypedLiteral.DateValue date }) when date.Value.Year >= 1000 =>
            date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ("TIME(6)", LiteralNode { Value: TypedLiteral.TimeValue time }) when time.Value.Ticks % 10 == 0 =>
            time.Value.ToString("HH:mm:ss.ffffff", CultureInfo.InvariantCulture),
        ("DATETIME(6)", LiteralNode { Value: TypedLiteral.TimestampValue stamp }) when stamp.Value.Kind == DateTimeKind.Unspecified &&
            stamp.Value.Year >= 1000 && stamp.Value <= LastLocalTimestamp && stamp.Value.Ticks % 10 == 0 => TimestampText(stamp.Value),
        _ => throw Unsupported("document.mysql.json-value.default", "The temporal outcome requires a fixed literal in the declared provider domain.")
    };

    private static string TimestampText(DateTime stamp) => stamp.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture);

    private static string SingleDefault(DocumentOutcome outcome) =>
        outcome.DefaultValue is LiteralNode { Value: TypedLiteral.FloatValue number } && float.IsFinite(number.Value)
            ? ((double)number.Value).ToString("R", CultureInfo.InvariantCulture)
            : throw Unsupported("document.mysql.json-value.default", "The FLOAT outcome requires a fixed finite Single literal.");

    private static KordaOrmException Unsupported(string operation, string message) => new("KORM-DIALECT-001", operation, message);
}
