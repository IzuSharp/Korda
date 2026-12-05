namespace Korda.Orm;

internal static class MySqlJsonScalarOutcomeWriter
{
    internal static void Write(JsonConstructionNode node, SqlNode document, string path, string store, JsonNumberTarget? bounded, ISqlWriter writer,
        MySqlJsonSelection? chain = null, JsonNumberTarget? numberInput = null)
    {
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, Unsupported);
        string extracted = prefix + "s", converted = prefix + "j";
        string value = converted + ".v", typed = converted + ".w";
        bool single = node.Returning == SqlTypes.NullableFloat32.Descriptor;
        string? wideTemporal = MySqlJsonTemporal.WiderTemporal(store);
        string? onEmpty = Outcome(node.OnEmpty, true);
        string? onError = Outcome(node.OnError, false);
        string literal = "'" + path.Replace("'", "''", StringComparison.Ordinal) + "'";

        // Native DEFAULT requires a literal. Keep the singular path's presence and unconverted JSON
        // beside the typed extraction so JSON null, absence and conversion failure remain distinct.
        writer.Write((single ? "(SELECT CAST(CAST(CASE WHEN " : "(SELECT CAST(CASE WHEN ") + converted + ".present=0 THEN ");
        MySqlJsonOutcome.WriteOutcome(writer, onEmpty, node.OnEmpty, store);
        string? outside = bounded is { } width ? typed + " NOT BETWEEN " + width.Minimum + " AND " + width.Maximum :
            single ? "ABS(" + typed + ")>" + JsonNumberTarget.MaximumSingle :
            store is "SIGNED" or "UNSIGNED" or "DOUBLE" ? null : MySqlJsonTemporal.InvalidResult(typed, store);
        if (wideTemporal is not null)
            outside += " OR " + converted + ".full_value IS NULL OR " + MySqlJsonTemporal.InvalidResult(converted + ".full_value", store);
        writer.Write(" WHEN " + value + " IS NULL OR JSON_TYPE(" + value + ")='NULL' THEN NULL WHEN " + typed + " IS NULL" +
            (outside is null ? "" : " OR " + outside) + " THEN ");
        MySqlJsonOutcome.WriteOutcome(writer, onError, node.OnError, store);
        writer.Write(" ELSE " + typed + (single ? " END AS FLOAT) AS DOUBLE)" : " END AS " + store + ")") +
            " FROM (SELECT " + extracted + ".present, " + extracted + ".v, ");
        if (store == "DOUBLE")
        {
            // The ordinary conversion also handles the binary64 overflow midpoint, signed zero and subnormals.
            MySqlJsonValueWriter.WriteDouble(new(DocumentOnOutcome.Null, null), () => writer.Write(extracted + ".v"),
                "'$'", "'$' RETURNING DOUBLE NULL ON EMPTY NULL ON ERROR", writer);
        }
        else
        {
            string conversion = "JSON_VALUE(" + extracted + ".v, '$' RETURNING " + store + " NULL ON EMPTY NULL ON ERROR)";
            if (bounded?.WideDecimal is { } wide) conversion = "CAST(" + conversion + " AS " + wide + ")";
            writer.Write(conversion);
        }
        writer.Write(" AS w");
        if (wideTemporal is not null)
            writer.Write(", JSON_VALUE(" + extracted + ".v, '$' RETURNING " + wideTemporal + " NULL ON EMPTY NULL ON ERROR) AS full_value");
        writer.Write(" FROM ");
        if (numberInput is { } numeric) MySqlJsonNumberInput.Write(document, path, literal, numeric, chain, writer);
        else if (chain is not null) chain.WriteScalarInput(document, writer);
        else
        {
            writer.Write("JSON_TABLE(CAST(");
            writer.Visit(document, 0);
            writer.Write(" AS JSON), '$' COLUMNS(present INT EXISTS PATH " + literal + ", v JSON PATH " + literal +
                " NULL ON EMPTY NULL ON ERROR))");
        }
        writer.Write(" AS " + extracted + " LIMIT 1) AS " + converted + ")");

        string? Outcome(DocumentOutcome outcome, bool empty)
        {
            if (outcome.Policy != DocumentOnOutcome.Error) return MySqlJsonOutcome.Fallback(outcome, store, Unsupported);
            if (empty) return "JSON_VALUE(JSON_OBJECT('actual'," + value + "), '$.missing' RETURNING " + store + " ERROR ON EMPTY)";
            if (store == "DOUBLE") return "JSON_VALUE(JSON_QUOTE(CONCAT('1e999',LEFT(" + value +
                ",0))), '$' RETURNING DOUBLE ERROR ON ERROR)";
            return "CASE WHEN " + typed + " IS NULL THEN JSON_VALUE(" + value + ", '$' RETURNING " + store +
                " ERROR ON ERROR) ELSE JSON_VALUE(JSON_ARRAY(" + typed + "), '$' RETURNING " + store + " ERROR ON ERROR) END";
        }
    }

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.mysql.json-value.default",
        "The outcome requires a typed literal inside the provider domain, a parameter, or a qualified outer column.");
}
