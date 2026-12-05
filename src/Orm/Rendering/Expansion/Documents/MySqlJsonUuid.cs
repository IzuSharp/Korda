namespace Korda.Orm;

internal static class MySqlJsonUuid
{
    internal static bool Accepts(SqlTypeDescriptor type) =>
        type == SqlTypes.Uuid.Descriptor || type == SqlTypes.NullableUuid.Descriptor;

    internal static void Require(ISqlWriter writer)
    {
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", "json-path.scalar.uuid",
                "document.json-table-path.uuid", ExpansionPhase.Dialect) ||
            !capabilities.Require("document.returning", "json-path.scalar.uuid").RequiredCodecIds.Contains("values.uuid.canonical"))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
    }

    // PostgreSQL accepts eight groups of four hexadecimal digits. Each group
    // boundary may contain a hyphen, and one pair of braces may enclose the input.
    // Both drivers read UUIDs in canonical D format.
    internal const string Canonical = "CASE WHEN OCTET_LENGTH(u.body)=CHAR_LENGTH(u.body) AND " +
        "u.body COLLATE utf8mb4_bin NOT REGEXP '[^0-9a-fA-F-]' AND " +
        "u.body COLLATE utf8mb4_bin REGEXP '^[0-9a-fA-F]{4}(-?[0-9a-fA-F]{4}){7}$' " +
        "THEN LOWER(CONCAT(LEFT(h.digits,8),'-',SUBSTRING(h.digits,9,4),'-',SUBSTRING(h.digits,13,4)," +
        "'-',SUBSTRING(h.digits,17,4),'-',SUBSTRING(h.digits,21,12))) END";

    internal static void WriteInput(string numeric, string text, bool query, ISqlWriter writer)
    {
        // A JSON number can itself spell a UUID when its exact PostgreSQL value
        // has 32 unsigned decimal digits and display scale zero. Keep only those
        // digits. A JSON_QUERY string retains quotes and cannot spell a UUID.
        writer.Write(" CROSS JOIN JSON_TABLE(JSON_ARRAY(CASE WHEN " + numeric +
            " THEN CASE WHEN m.signum=1 AND p.point=32 AND p.scale_digits=0 AND CHAR_LENGTH(c.digits) BETWEEN 1 AND 32 " +
            "THEN RPAD(c.digits,32,'0') END");
        if (!query) writer.Write(" WHEN v.kind='STRING' AND OCTET_LENGTH(" + text + ") BETWEEN 32 AND 41 THEN " + text);
        writer.Write(" END), '$' COLUMNS(word VARCHAR(41) CHARACTER SET utf8mb4 PATH '$[0]')) AS t " +
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(CASE WHEN LEFT(t.word,1)='{' AND RIGHT(t.word,1)='}' " +
            "THEN SUBSTRING(t.word,2,CHAR_LENGTH(t.word)-2) ELSE t.word END), " +
            "'$' COLUMNS(body VARCHAR(41) CHARACTER SET utf8mb4 PATH '$[0]')) AS u " +
            "CROSS JOIN JSON_TABLE(JSON_ARRAY(REPLACE(u.body,'-','')), '$' COLUMNS(digits VARCHAR(41) PATH '$[0]')) AS h");
    }
}
