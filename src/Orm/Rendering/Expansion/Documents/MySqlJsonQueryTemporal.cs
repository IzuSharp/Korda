namespace Korda.Orm;

internal static class MySqlJsonQueryTemporal
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Operation != FunctionId.JsonQuery || node.Returning is not { } target)
            return false;
        var optional = MySqlJsonTemporal.Optional(target) ?? target;
        string? store = MySqlJsonTemporal.Store(optional);
        if (store is null ||
            node.Arguments is not [JsonConstructionNode document, LiteralNode { Value: TypedLiteral.TextValue path }] ||
            SingleTargetJsonPath.Normalize(path.Value, writer.Profile.Family) is not { } sqlPath ||
            SqliteJsonSequenceWriter.Parse(path.Value, out _) is not { } steps ||
            SqliteJsonFixedInput.Select(document, steps) is not { } item ||
            SqlSemanticBuilder.RelationalFieldType(item) is not { } source ||
            !ExactlyRepresentable(source, optional))
            return false;
        bool omitNull = document is { Operation: FunctionId.JsonArray, NullPolicy: DocumentNullPolicy.Absent,
            Arguments.Length: 1 } && steps.Count == 1;
        if (sqlPath.Contains('\\') && writer.Profile.Settings.GetValueOrDefault("NO_BACKSLASH_ESCAPES") != "on")
            return false;

        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-query.constructed-temporal",
                "document.mysql-family.constructed-temporal", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string alias = MySqlJsonScalarScope.Prefix(node, writer, Unsupported) + "j";
        string present = alias + ".present";
        string value = alias + ".item";
        writer.Write("(SELECT CAST(CASE WHEN " + present + "=0" + (omitNull ? " OR " + value + " IS NULL" : "") + " THEN ");
        Outcome(node.OnEmpty);
        // PostgreSQL temporal input accepts the single ISO item even with an array
        // wrapper. Converting a serialized JSON null selects ON ERROR.
        writer.Write(" WHEN " + value + " IS NULL THEN ");
        Outcome(node.OnError);
        writer.Write(" ELSE " + value + " END AS " + store + ") FROM JSON_TABLE(");
        writer.Visit(omitNull ? document with { NullPolicy = DocumentNullPolicy.Null } : document, 0);
        string literal = "'" + sqlPath.Replace("'", "''", StringComparison.Ordinal) + "'";
        writer.Write(", '$' COLUMNS(present INT EXISTS PATH " + literal + ", item " + store + " PATH " + literal +
            " NULL ON EMPTY NULL ON ERROR)) AS " + alias + ")");
        return true;

        void Outcome(DocumentOutcome outcome)
        {
            if (outcome.Policy is DocumentOnOutcome.Error or DocumentOnOutcome.EmptyObject or DocumentOnOutcome.EmptyArray)
                writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS e WHERE " + present + " IS NOT NULL)");
            else
                MySqlJsonOutcome.WriteOutcome(writer, MySqlJsonOutcome.Fallback(outcome, store, Unsupported), outcome, store);
        }
    }

    private static bool ExactlyRepresentable(SqlTypeDescriptor source, SqlTypeDescriptor target)
    {
        var optional = MySqlJsonTemporal.Optional(source) ?? source;
        if (optional == target) return true;
        // A captured temporal has already passed the source precision check. Widening
        // its fractional precision cannot round at a tie or carry into the next day.
        return optional.Facets.Precision is int input && target.Facets.Precision is int output &&
            input >= 0 && input < output && (optional with { Facets = optional.Facets with { Precision = output } }) == target;
    }

    private static KordaOrmException Unsupported() => new("KORM-DIALECT-001", "document.json-table-path.default-scope",
        "A temporal JSON_QUERY fallback requires a typed literal, parameter or visible column.");
}
