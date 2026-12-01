using System.Globalization;

namespace Korda.Orm;

internal static class MariaJsonNumberWriter
{
    internal static void Write(JsonConstructionNode node, SqlNode document, string sqlPath,
        JsonNumberTarget target, ISqlWriter writer)
    {
        // The enclosing SELECT has already bound each outer column. Keep the three private
        // JSON_TABLE aliases disjoint even when an outer table uses one of the same names.
        string prefix = LocalPrefix(node, target, writer);
        string? empty = Outcome(node.OnEmpty, target, prefix);
        string? error = Outcome(node.OnError, target, prefix);
        bool floating = target.Store == "DOUBLE";
        bool single = node.Returning == SqlTypes.NullableFloat32.Descriptor;
        writer.Write(single ? "(SELECT CAST(CAST(" : "(SELECT CAST(");
        writer.Write($"CASE WHEN {prefix}j.present=0 THEN ");
        WriteOutcome(empty, node.OnEmpty, target, writer);
        writer.Write($" WHEN {prefix}j.v IS NULL OR JSON_TYPE({prefix}j.v)='NULL' THEN NULL WHEN ");
        if (floating)
        {
            // JSON_TABLE reports a warning and substitutes a number for malformed or out-of-range input.
            writer.Write($"{prefix}j.w IS NULL OR (JSON_TYPE({prefix}j.v)<>'BOOLEAN' AND " +
                $"(JSON_TYPE({prefix}j.v) NOT IN ('INTEGER','DOUBLE','STRING') OR NOT (BINARY {prefix}j.t REGEXP BINARY '{JsonNumberDigits.NumberPattern}'))) OR ");
            if (single)
                writer.Write($"ABS({prefix}j.w)>{target.Maximum}");
            else
            {
                // Saturated values and valid values that round to Double.MaxValue have the same wire value.
                // Compare the normalized magnitude only when the native result equals a finite endpoint.
                writer.Write($"(ABS({prefix}j.w)={target.Maximum} AND {JsonNumberDigits.OverflowsDouble(prefix)})");
            }
            writer.Write(" THEN ");
        }
        else
            writer.Write($"{prefix}k.n IS NULL OR {prefix}k.n NOT BETWEEN {target.Minimum} AND {target.Maximum} THEN ");
        WriteOutcome(error, node.OnError, target, writer);
        // A FLOAT sent directly as text loses low bits. The existing checked Single reader accepts its exact widening.
        writer.Write(floating ? $" ELSE {prefix}j.w" : $" ELSE {prefix}k.n");
        writer.Write(single ? " END AS FLOAT) AS DOUBLE)" : $" END AS {target.Store})");
        writer.Write(" FROM JSON_TABLE(");
        writer.Visit(document, 0);
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH '" + sqlPath + "', v JSON PATH '" + sqlPath +
            "' NULL ON EMPTY NULL ON ERROR, t LONGTEXT PATH '" + sqlPath + "' NULL ON EMPTY NULL ON ERROR");
        if (floating) writer.Write(", w DOUBLE PATH '" + sqlPath + "' NULL ON EMPTY NULL ON ERROR");
        writer.Write($")) AS {prefix}j");
        if (!floating) WriteNumber(target, prefix, writer);
        else if (!single) JsonNumberDigits.Write(prefix, 309, writer, $"ABS({prefix}j.w)={target.Maximum}");
        writer.Write(")");
    }

    private static string LocalPrefix(JsonConstructionNode node, JsonNumberTarget target, ISqlWriter writer)
    {
        string? Qualifier(DocumentOutcome outcome)
        {
            if (outcome.DefaultValue is not ColumnNode column) return null;
            if (column.ConversionId is not null || writer is not RenderContext context ||
                context.Scope.UnqualifiedTarget == column.Relation)
                throw UnsupportedDefault(target);
            return context.Scope.Relation(column.Relation).Segments[0];
        }

        string? empty = Qualifier(node.OnEmpty), error = Qualifier(node.OnError);
        string prefix = "";
        for (int i = 0; Shadows(empty) || Shadows(error); i++)
            prefix = "q" + i.ToString(CultureInfo.InvariantCulture);
        return prefix;

        bool Shadows(string? name) => name is not null &&
            (name.Equals(prefix + "j", StringComparison.OrdinalIgnoreCase) ||
             name.Equals(prefix + "s", StringComparison.OrdinalIgnoreCase) ||
             name.Equals(prefix + "k", StringComparison.OrdinalIgnoreCase));
    }

    private static KordaOrmException UnsupportedDefault(JsonNumberTarget target) => new("KORM-DIALECT-001",
        target.Store switch
        {
            "SIGNED" or "UNSIGNED" => "document.maria.json-value.integer-default",
            "DOUBLE" => "document.maria.json-value.float-default",
            _ => "document.maria.json-value.decimal-default"
        },
        "The numeric outcome requires a typed literal, parameter or qualified outer column.");

    private static void WriteNumber(JsonNumberTarget target, string prefix, ISqlWriter writer)
    {
        // DECIMAL(65,0) truncates the mantissa before applying a large opposing exponent.
        // Keep all target digits and one rounding digit, then normalize the short coefficient before conversion.
        int integerDigits = target.Precision - target.Scale;
        string highest = (integerDigits - 1).ToString(CultureInfo.InvariantCulture);
        string lowest = (-target.Scale - 1).ToString(CultureInfo.InvariantCulture);
        string overflowExponent = integerDigits.ToString(CultureInfo.InvariantCulture);
        string scale = target.Scale.ToString(CultureInfo.InvariantCulture);
        JsonNumberDigits.Write(prefix, target.Precision + 1, writer);
        writer.Write($" CROSS JOIN JSON_TABLE(CASE WHEN JSON_TYPE({prefix}j.v)='BOOLEAN' THEN {prefix}j.v WHEN {prefix}s.sig IS NULL THEN 'null'" +
            $" WHEN {prefix}s.sig='' OR {prefix}s.dot_pos+{prefix}s.exp10 < " + lowest + $" THEN '0' WHEN {prefix}s.dot_pos+{prefix}s.exp10 > " + highest + " THEN '1e" + overflowExponent + "'" +
            $" ELSE CONCAT(IF({prefix}s.neg,'-',''),LEFT({prefix}s.sig,1),'.',COALESCE(NULLIF(SUBSTRING({prefix}s.sig,2),''),'0')," +
            $"'e',{prefix}s.dot_pos+{prefix}s.exp10) END, '$' COLUMNS(n DECIMAL(65," + scale + $") PATH '$' NULL ON ERROR)) AS {prefix}k");
    }

    private static void WriteOutcome(string? sql, DocumentOutcome outcome, JsonNumberTarget target, ISqlWriter writer)
    {
        if (sql is not null) { writer.Write(sql); return; }
        writer.Write("CAST(");
        writer.Visit(outcome.DefaultValue!, 0);
        writer.Write(" AS " + target.Store + ")");
    }

    private static string? Outcome(DocumentOutcome outcome, JsonNumberTarget target, string prefix) => outcome.Policy switch
    {
        DocumentOnOutcome.Default or DocumentOnOutcome.Null => "NULL",
        DocumentOnOutcome.Error => $"(SELECT NULL FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE {prefix}j.present>=0)",
        DocumentOnOutcome.Value when outcome.DefaultValue is ParameterNode or ColumnNode => null,
        DocumentOnOutcome.Value when outcome.DefaultValue is LiteralNode { Value: TypedLiteral.NullValue } => "NULL",
        DocumentOnOutcome.Value when JsonNumberTarget.FixedValue(outcome, target.Store) is { } value => value,
        _ => throw UnsupportedDefault(target)
    };
}
