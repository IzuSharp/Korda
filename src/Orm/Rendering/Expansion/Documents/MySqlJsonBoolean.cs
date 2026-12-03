namespace Korda.Orm;

internal static class MySqlJsonBoolean
{
    internal static bool Accepts(SqlTypeDescriptor type) =>
        type == SqlTypes.NullableBoolean.Descriptor || type == SqlTypes.Boolean.Descriptor;

    internal static void Require(ISqlWriter writer, string availability)
    {
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", availability,
                "document.json-table-path.boolean", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
    }

    // PostgreSQL accepts unambiguous ASCII prefixes. Use a binary comparison to keep
    // accent-insensitive server collations from admitting different words.
    internal static string Word(string value)
    {
        const string whitespace = "CHAR(9,10,11,12,13,32 USING utf8mb4)";
        string word = "BINARY LOWER(REGEXP_REPLACE(" + value + ",CONCAT('^['," + whitespace + ",']+|['," + whitespace + ",']+$'),''))";
        return "CASE " + word + " WHEN '1' THEN 1 WHEN 't' THEN 1 WHEN 'tr' THEN 1 WHEN 'tru' THEN 1" +
            " WHEN 'true' THEN 1 WHEN 'y' THEN 1 WHEN 'ye' THEN 1 WHEN 'yes' THEN 1 WHEN 'on' THEN 1" +
            " WHEN '0' THEN 0 WHEN 'f' THEN 0 WHEN 'fa' THEN 0 WHEN 'fal' THEN 0 WHEN 'fals' THEN 0" +
            " WHEN 'false' THEN 0 WHEN 'n' THEN 0 WHEN 'no' THEN 0 WHEN 'of' THEN 0 WHEN 'off' THEN 0 END";
    }
}
