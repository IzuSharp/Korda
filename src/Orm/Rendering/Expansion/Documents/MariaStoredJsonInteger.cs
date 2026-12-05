namespace Korda.Orm;

internal static class MariaStoredJsonInteger
{
    internal static bool TryWrite(JsonConstructionNode node, ColumnNode document, ColumnNode path, ISqlWriter writer)
    {
        var profile = writer.Profile;
        if (profile.Family != DatabaseFamily.MariaDb || node.Wrapper == JsonWrapper.Unconditional ||
            node.Returning != SqlTypes.DecimalInteger.Descriptor && node.Returning != SqlTypes.NullableDecimalInteger.Descriptor ||
            MySqlStoredJsonPath.Table(document, path, writer) is null) return false;
        var capabilities = ((RenderContext)writer).Capabilities;
        const string availability = "json-query.stored-document-path-integer";
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability, "document.mysql-family.checked-number", ExpansionPhase.Dialect) ||
            !capabilities.Require("document.returning", availability).RequiredCodecIds.Contains("mariadb.decimal-integer.exact.v1"))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        MySqlJsonOutcomePolicy.Validate(node, writer);
        string prefix = MySqlJsonScalarScope.Prefix(node, writer, () => ExpansionSelect.Unsupported(profile, "document.json-table-path.default-scope"));
        string input = MySqlStoredJsonPath.Column(document, writer);
        string selector = MySqlStoredJsonPath.Column(path, writer);
        string documentStatus = prefix + "k";
        string present = prefix + "status.present";
        string digits = prefix + "s";
        string whole = "(" + digits + ".dot_pos+" + digits + ".exp10+1)";
        const string store = "DECIMAL(65,0)";

        // Input conversion precedes the path outcomes, including errors in unselected siblings.
        writer.Write("(SELECT CAST(CASE WHEN " + documentStatus + ".present<-1 THEN ABS(" + documentStatus + ".present) ELSE ");
        MySqlStoredJsonPath.WritePathGuard(path, writer, () =>
        {
            writer.Write("CASE WHEN " + input + " IS NULL THEN NULL ELSE ");
            MySqlJsonExactNumberResult.WriteOutcome(node.OnError, store, "COALESCE(CHAR_LENGTH(" + selector + "),0)", writer);
            writer.Write(" END");
        });
        writer.Write("CASE WHEN " + MySqlMemberIndexTokens.Depth(selector) + ">@@max_recursive_iterations AND " +
            input + " IS NOT NULL THEN (SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS depth_limit WHERE " +
            selector + " IS NOT NULL) ELSE (SELECT CASE WHEN " + present + " IS NULL THEN NULL WHEN " + present + "=0 THEN ");
        MySqlJsonExactNumberResult.WriteOutcome(node.OnEmpty, store, present, writer);
        writer.Write(" WHEN " + present + "<>1 OR " + digits + ".sig IS NULL THEN ");
        MySqlJsonExactNumberResult.WriteOutcome(node.OnError, store, present, writer);
        writer.Write(" WHEN " + digits + ".sig<>'' AND (" + digits + ".more<>0 OR " + whole + ">65 OR " + whole +
            "<CHAR_LENGTH(TRIM(TRAILING '0' FROM " + digits + ".sig))) THEN ABS(CAST('-9223372036854775808' AS SIGNED)+IF(" +
            present + "=1,0,1)) ELSE " + MySqlJsonExactLiteral.DecimalText(prefix) + " END FROM ");
        MariaStoredJsonPath.WriteSources(document, path, false, prefix, writer, includeScalarText: true);
        MariaJsonNumericDigits.WriteSelected(prefix, writer);
        writer.Write(") END END) END AS " + store + ") FROM ");
        MySqlJsonNumericDocument.WriteMariaRootTypeSource(document, documentStatus, writer);
        writer.Write(" AS " + documentStatus + ")");
        return true;
    }
}
