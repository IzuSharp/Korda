namespace Korda.Orm;

internal static class MariaRowSelectorDate
{
    internal static bool TryWrite(JsonConstructionNode node, ISqlWriter writer)
    {
        if (node.Returning is not { } type || type != SqlTypes.Date.Descriptor && type != SqlTypes.NullableDate.Descriptor ||
            node.Arguments is not [ParameterNode { ConversionId: null, Constraint: ParameterValueConstraint.None } document, ColumnNode selector] ||
            writer is not RenderContext context || MySqlStoredJsonPath.Table(document, selector, writer) is not { } table)
            return false;

        bool query = node.Operation == FunctionId.JsonQuery;
        if (query && node.Wrapper is not (JsonWrapper.Default or JsonWrapper.Without)) return false;
        string availability = query ? "json-query.frozen-date-row-selector" : "json-value.frozen-date-row-selector";
        if (!ExpansionLowering.Emulated(context.Capabilities, "document.returning", availability,
                "document.mysql-family.temporal-json-item", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(writer.Profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        bool skipped = context.FrozenProjectionRuns(node, out _, allowStoredPathRows: true) == false;
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, () =>
            ExpansionSelect.Unsupported(writer.Profile, "document.json-table-path.default-scope"));
        string path = MySqlStoredJsonPath.Column(selector, writer);
        string selected = prefix + "item.outcome";
        string status = prefix + "input.kind";

        // Inspect the complete frozen document only when the projection runs. The
        // path and ON EMPTY/ON ERROR values are supplied by the current table row.
        writer.Write("(SELECT CAST(CASE WHEN " + status + "=2 THEN NULL WHEN " + status + "<-1 THEN ABS(" + status + ") ELSE ");
        MySqlStoredJsonPath.WritePathGuard(selector, writer, () =>
            MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnError, false, "COALESCE(CHAR_LENGTH(" + path + "),0)", "DATE", writer));
        writer.Write("CASE WHEN " + MySqlMemberIndexTokens.Depth(path) + ">@@max_recursive_iterations THEN " +
            "(SELECT t FROM (SELECT 1 AS t UNION ALL SELECT 2) AS depth_limit WHERE " + path + " IS NOT NULL) " +
            "WHEN " + selected + " IS NULL THEN ");
        MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnEmpty, true, "COALESCE(CHAR_LENGTH(" + path + "),0)", "DATE", writer);
        writer.Write(" WHEN " + selected + "='null' THEN NULL WHEN " + selected + "='error' THEN ");
        MySqlJsonQueryTemporalWriter.WriteOutcome(node.OnError, false, selected, "DATE", writer);
        writer.Write(" ELSE " + selected + " END END) END AS DATE) FROM JSON_TABLE(JSON_ARRAY(");
        MySqlJsonNumericDocument.Write(writer, () =>
        {
            string parameter = context.CollectParameter(document.Slot, -1, document.Type,
                skipped ? ParameterValueConstraint.None : ParameterValueConstraint.MySqlJsonRowPathDate,
                skipped ? null : new(null, type, query) { UnwrappedQuery = query });
            writer.Write(skipped ? "CASE WHEN FALSE THEN " + parameter + " ELSE NULL END" : parameter);
        }, MySqlJsonNumericDocument.Result.RootTypeStatus);
        writer.Write("),'$' COLUMNS(kind BIGINT PATH '$[0]')) AS " + prefix + "input CROSS JOIN JSON_TABLE(JSON_ARRAY(");
        MariaStoredJsonPath.WriteDateOutcome(table, document, selector, query, writer);
        writer.Write("),'$' COLUMNS(outcome VARCHAR(32) PATH '$[0]')) AS " + prefix + "item)");
        return true;
    }
}
