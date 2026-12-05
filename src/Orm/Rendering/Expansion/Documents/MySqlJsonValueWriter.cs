using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonValueWriter
{
    internal static void Write(JsonConstructionNode node, ISqlWriter writer)
    {
        if (writer.Profile.MinimumVersion < new Version(8, 4) || writer.Profile.MaximumExclusive > new Version(8, 5, 0, 0))
            throw Unsupported("document.mysql.json-value.version", "The supported MySQL JSON_VALUE profile is 8.4.");

        // A JSON null or SQL NULL can return SQL NULL even with ERROR on both exceptional outcomes.
        MySqlJsonOutcomePolicy.Validate(node, writer);
        var type = node.Returning;
        bool single = type == SqlTypes.NullableFloat32.Descriptor;
        var bounded = JsonNumberTarget.NarrowInteger(type) ?? JsonNumberTarget.FacetedDecimal(type);
        string? wideDecimal = bounded?.WideDecimal;
        string result = bounded?.Store ?? MySqlJsonTemporal.Store(type) ?? (type == SqlTypes.NullableInt64.Descriptor ? "SIGNED" :
            type == SqlTypes.NullableUInt64.Descriptor ? "UNSIGNED" :
            single || type == SqlTypes.NullableFloat64.Descriptor ? "DOUBLE" :
            throw (type?.Id.Value switch
            {
                "decimal" => Unsupported("document.mysql.json-value.decimal-facets", "DECIMAL requires an explicit precision up to 28 and a scale within that precision."),
                "date" or "time" or "timestamp" or "timestamptz" => Unsupported("document.mysql.json-value.temporal-domain", "The temporal target requires a supported nullable type and precision with a checked provider domain."),
                _ => Unsupported("document.mysql.json-value.returning", "JSON_VALUE requires a supported nullable result with its exact facets.")
            }));
        var numeric = type is null ? null : JsonNumberTarget.ForReturnType(type);
        if (MySqlJsonSelection.CapturedValue(node, writer, numeric is null ? "temporal" : "number") is { } captured)
        {
            MySqlJsonScalarOutcomeWriter.Write(node, node.Arguments[0], "$", result, bounded, writer, captured, numeric);
            return;
        }
        if (node.Arguments is not [var document, LiteralNode { Value: TypedLiteral.TextValue path }])
            throw Unsupported("document.mysql.json-value.path", "MySQL requires a literal JSON_VALUE path during statement preparation.");

        // The frozen MySQL profile uses NO_BACKSLASH_ESCAPES. Preserve backslashes
        // in quoted JSON member names only when the physical SQL mode agrees.
        bool noBackslashEscapes = writer.Profile.Settings.TryGetValue("NO_BACKSLASH_ESCAPES", out var mode) && mode == "on";
        if (path.Value.IndexOf((char)0) >= 0 || (!noBackslashEscapes && path.Value.Contains((char)92)))
            throw Unsupported("document.mysql.json-value.path-spelling", "This path requires the declared NO_BACKSLASH_ESCAPES mode.");

        if (MySqlJsonMemberChain.ForInput(document, path.Value) is { } chain)
        {
            // Tagging changes a JSON number's internal type until extraction.
            // Type methods and predicates must see their native input kinds.
            var rawNumber = document is (ParameterNode or LiteralNode) && type is not null &&
                chain.Steps.All(step => step is not (MySqlJsonMemberChain.Filter or MySqlJsonMemberChain.ItemMethod))
                ? JsonNumberTarget.ForReturnType(type) : null;
            MySqlJsonScalarOutcomeWriter.Write(node, document, "$", result, bounded, writer, chain, rawNumber);
            return;
        }
        if (document is (ParameterNode or LiteralNode) && type is not null && JsonNumberTarget.ForReturnType(type) is { } numberTarget &&
            SingleTargetJsonPath.Normalize(path.Value, DatabaseFamily.MySql) is { } numericPath)
        {
            MySqlJsonScalarOutcomeWriter.Write(node, document, numericPath, result, bounded, writer, numberInput: numberTarget);
            return;
        }
        bool temporal = result is "DATE" or "TIME(6)" or "DATETIME(6)";
        if (MySqlJsonTemporal.WiderTemporal(result) is not null ||
            node.OnEmpty.DefaultValue is ParameterNode or ColumnNode || node.OnError.DefaultValue is ParameterNode or ColumnNode)
        {
            if (SingleTargetJsonPath.Normalize(path.Value, DatabaseFamily.MySql) is not { } singular)
                throw Unsupported("document.mysql.json-value.path-cardinality", "A typed scalar fallback requires a fixed singular path.");
            MySqlJsonScalarOutcomeWriter.Write(node, document, singular, result, bounded, writer);
            return;
        }
        var onEmpty = Outcome(node.OnEmpty, result, type!);
        var onError = Outcome(node.OnError, result, type!);
        if (bounded is { } number)
        {
            string failure = node.OnError.Policy switch
            {
                DocumentOnOutcome.Error => "JSON_VALUE(JSON_ARRAY(j.v), '$' RETURNING " + result + " ERROR ON ERROR)",
                DocumentOnOutcome.Value => onError == "NULL" ? "NULL" : FixedNumberDefault(node.OnError, result),
                _ => "NULL"
            };
            writer.Write("(SELECT CAST(CASE WHEN j.v NOT BETWEEN " + number.Minimum + " AND " + number.Maximum +
                " THEN " + failure + " ELSE j.v END AS " + result + ") FROM (SELECT ");
        }
        else if (temporal)
        {
            // MySQL DATE can contain zero or incomplete dates, and TIME can contain a signed duration.
            // Inspect the native result once before exposing the provider's date and time-of-day domains.
            string invalid = MySqlJsonTemporal.InvalidResult("j.v", result);
            string failure = node.OnError.Policy switch
            {
                DocumentOnOutcome.Value when onError != "NULL" => "CAST('" + MySqlJsonTemporal.Literal(node.OnError.DefaultValue, result) + "' AS " + result + ")",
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
                writer.Write("CASE WHEN ABS(j.v) > " + JsonNumberTarget.MaximumSingle + " THEN " + overflow + " ELSE j.v END");
            }
            // FLOAT text metadata loses low binary32 bits. The result reader checks the widened exact value.
            writer.Write(" AS FLOAT) AS DOUBLE) FROM (SELECT ");
        }
        // JSON_VALUE may round through the facet boundary. A derived DECIMAL(p,s) would
        // silently clamp the value before the range check; widen only that intermediate.
        if (wideDecimal is not null) writer.Write("CAST(");
        string pathSql = "'" + path.Value.Replace("'", "''", StringComparison.Ordinal) + "'";
        string clauses = pathSql + " RETURNING " + result +
            (onEmpty.Length == 0 ? "" : " " + onEmpty + " ON EMPTY") +
            (onError.Length == 0 ? "" : " " + onError + " ON ERROR");
        if (result == "DOUBLE") WriteDouble(node.OnError, () => writer.Visit(document, 0), pathSql, clauses, writer);
        else
        {
            // PREPARE otherwise infers a generic document marker that JSON_VALUE rejects.
            writer.Write("JSON_VALUE(CAST(");
            writer.Visit(document, 0);
            writer.Write(" AS JSON), " + clauses + ")");
        }
        if (wideDecimal is not null) writer.Write(" AS " + wideDecimal + ")");
        if (single || bounded.HasValue || temporal) writer.Write(" AS v LIMIT 1) AS j)");
    }

    internal static void WriteDouble(DocumentOutcome outcome, Action writeDocument, string path, string clauses, ISqlWriter writer)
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
        writeDocument();
        writer.Write(" AS JSON) AS doc LIMIT 1) AS d CROSS JOIN JSON_TABLE(d.doc, '$' COLUMNS(v JSON PATH " + path +
            " NULL ON EMPTY NULL ON ERROR, t LONGTEXT PATH " + path + " NULL ON EMPTY NULL ON ERROR, w DOUBLE PATH " + path +
            " NULL ON EMPTY NULL ON ERROR)) AS j");
        JsonNumberDigits.Write("", 309, writer, "j.w IS NULL AND JSON_TYPE(j.v)='STRING'");
        writer.Write(")");
    }

    private static string FixedNumberDefault(DocumentOutcome outcome, string store) =>
        JsonNumberTarget.FixedValue(outcome, store) ??
        throw Unsupported("document.mysql.json-value.default", "The numeric outcome requires a fixed literal of its declared type.");

    private static string Outcome(DocumentOutcome outcome, string result, SqlTypeDescriptor type) => outcome.Policy switch
    {
        DocumentOnOutcome.Default => "",
        DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => "ERROR",
        DocumentOnOutcome.Value when (result is "DATE" or "TIME(6)" or "DATETIME(6)" || type.Id.Value == "decimal") &&
            outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
        DocumentOnOutcome.Value when result is "DATE" or "TIME(6)" or "DATETIME(6)" => "DEFAULT '" + (MySqlJsonTemporal.Literal(outcome.DefaultValue, result) ?? throw Unsupported("document.mysql.json-value.default", "The temporal outcome requires a fixed literal in the declared provider domain.")) + "'",
        DocumentOnOutcome.Value when type == SqlTypes.NullableFloat32.Descriptor =>
            "DEFAULT '" + SingleDefault(outcome) + "'",
        DocumentOnOutcome.Value when result is "SIGNED" or "UNSIGNED" => "DEFAULT '" + FixedNumberDefault(outcome, result) + "'",
        DocumentOnOutcome.Value when result == "DOUBLE" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.DoubleValue number } && double.IsFinite(number.Value) =>
            "DEFAULT '" + number.Value.ToString("R", CultureInfo.InvariantCulture) + "'",
        DocumentOnOutcome.Value when type.Id.Value == "decimal" && outcome.DefaultValue is LiteralNode { Value: TypedLiteral.DecimalValue number } =>
            "DEFAULT '" + number.Value.ToString(CultureInfo.InvariantCulture) + "'",
        _ => throw Unsupported("document.mysql.json-value.default", "MySQL requires a finite fixed literal of the declared JSON_VALUE return type.")
    };

    private static string SingleDefault(DocumentOutcome outcome) =>
        outcome.DefaultValue is LiteralNode { Value: TypedLiteral.FloatValue number } && float.IsFinite(number.Value)
            ? ((double)number.Value).ToString("R", CultureInfo.InvariantCulture)
            : throw Unsupported("document.mysql.json-value.default", "The FLOAT outcome requires a fixed finite Single literal.");

    private static KordaOrmException Unsupported(string operation, string message) => new("KORM-DIALECT-001", operation, message);
}
