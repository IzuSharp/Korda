namespace Korda.Orm;

// Both fixed and captured selectors return the selected JSON item and its cardinality.
internal abstract record MySqlJsonSelection
{
    internal abstract void Write(SqlNode document, bool wrapped, ISqlWriter writer, bool keepNumberText = false);

    private sealed record Captured(ParameterNode Selector) : MySqlJsonSelection
    {
        internal override void Write(SqlNode document, bool wrapped, ISqlWriter writer, bool keepNumberText = false) =>
            MySqlBoundJsonPath.Write(document, Selector, wrapped, writer, keepNumberText);
    }

    internal static MySqlJsonSelection? CapturedValue(JsonConstructionNode node, ISqlWriter writer, string domain)
    {
        if (node.Arguments is not [ParameterNode or LiteralNode, ParameterNode path] || path.Type != SqlTypes.Text.Descriptor)
            return null;
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-value.checked-path." + domain,
                "document.mysql-family.selected-" + domain, ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
        return new Captured(path);
    }

    // A non-scalar JSON item enters the existing checked numeric conversion's ON ERROR
    // arm. A missing item and a present JSON null keep their distinct presence flags.
    internal void WriteScalarInput(SqlNode document, ISqlWriter writer, bool keepNumberText = false)
    {
        writer.Write("(SELECT CASE WHEN matched.present=0 THEN 0 ELSE 1 END AS present, " +
            "CASE WHEN matched.present IN (0,1) THEN matched.v ELSE JSON_ARRAY() END AS v FROM ");
        Write(document, false, writer, keepNumberText);
        writer.Write(" AS matched)");
    }

    internal virtual void WriteMariaScalarSources(SqlNode document, string prefix, string columns, ISqlWriter writer)
    {
        writer.Write("(SELECT picked.present,decoded.* FROM ");
        WriteScalarInput(document, writer);
        writer.Write(" AS picked CROSS JOIN JSON_TABLE(COALESCE(picked.v,'null'),'$' COLUMNS(v JSON PATH '$'" +
            columns + ")) AS decoded) AS " + prefix + "j");
    }
}
