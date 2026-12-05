namespace Korda.Orm;

internal static class MySqlJsonBinary
{
    internal static void Require(ISqlWriter writer, bool query)
    {
        var profile = writer.Profile;
        var capabilities = writer is RenderContext context ? context.Capabilities :
            profile.Rules?.DescribeCapabilities(profile) ?? ExpansionCatalog.Describe(profile);
        if (!ExpansionLowering.Emulated(capabilities, "document.returning", query ? "json-query.serialized.binary" : "json-value.scalar.binary",
                "document.json-table-path.binary", ExpansionPhase.Dialect))
            throw ExpansionSelect.Unsupported(profile, "document.returning.unimplemented-or-invalid-rule");
    }

    // PostgreSQL bytea_in accepts either hex pairs with whitespace between
    // pairs or UTF-8 bytes with doubled backslashes and three-digit octal escapes.
    // SQL NULL signals an invalid conversion to the caller's ON ERROR arm.
    internal static void WriteWord(string word, ISqlWriter writer, string cuts = "bc")
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        string octets = "CONVERT(" + word + " USING binary)";
        const string spaces = "CHAR(9,10,13,32 USING utf8mb4)";
        string hex = "SUBSTRING(" + word + ",3) COLLATE utf8mb4_bin";
        // Literal replacement stays within the packet when the entire hex input
        // contains whitespace. ICU's replacement buffer can exceed that limit.
        string digits = hex;
        foreach (var space in new[] { 9, 10, 13, 32 })
            digits = $"REPLACE({digits},CHAR({space} USING utf8mb4),'')";
        writer.Write("CASE WHEN BINARY LEFT(" + word + ",2)=X'5C78' THEN CASE WHEN " + hex +
            " NOT REGEXP CONCAT('[^0-9a-fA-F'," + spaces + ",']') AND " + hex +
            " REGEXP CONCAT('^['," + spaces + ",']*([0-9a-fA-F]{2}['," + spaces + ",']*)*$') THEN " +
            "UNHEX(" + digits + ") END " +
            "WHEN LOCATE(CHAR(92)," + word + ")=0 THEN CONVERT(" + word + " USING binary) " +
            "WHEN OCTET_LENGTH(" + word + ")<=@@max_allowed_packet DIV 6 THEN " + DecodeEscapes(word, mysql) +
            " ELSE CONCAT(");
        for (int i = 0; i < 8; i++)
        {
            string start = i == 0 ? "0" : cuts + ".c" + i;
            string count = i == 7 ? "" : "," + cuts + ".c" + (i + 1) + "-" + start;
            if (i != 0) writer.Write(",");
            writer.Write(DecodeEscapes("SUBSTRING(" + octets + "," + start + "+1" + count + ")", mysql));
        }
        writer.Write(") END");
    }

    // ICU uses UTF-16 for its replacement buffer. One input byte can take six
    // workspace bytes once hex digits and their delimiter have been marked.
    // Cutting in eighths bounds each buffer without splitting an octal escape
    // or the two backslashes representing a literal backslash.
    internal static void WriteCuts(string word, ISqlWriter writer, string quarters = "bq", string positions = "bp", string cuts = "bc")
    {
        string octets = "CONVERT(" + word + " USING binary)";
        string first = "IF(OCTET_LENGTH(" + word + ")>@@max_allowed_packet DIV 6,OCTET_LENGTH(" + word + ") DIV 8,0)";
        WritePositions(i => i + "*" + first, quarters, writer);
        string Candidate(int i)
        {
            string n = quarters + ".c" + i;
            return "CASE WHEN " + n + "=0 THEN 0 WHEN ORD(SUBSTRING(" + octets + "," + n + ",1))=92 THEN " + n +
                " WHEN ORD(SUBSTRING(" + octets + "," + n + "-1,1))=92 THEN " + n + "-1" +
                " WHEN ORD(SUBSTRING(" + octets + "," + n + "-2,1))=92 THEN " + n + "-2 ELSE " + n + " END";
        }
        WritePositions(Candidate, positions, writer);
        string Boundary(int i)
        {
            string n = positions + ".c" + i;
            return n + "-MOD(" + n + "-OCTET_LENGTH(TRIM(TRAILING X'5C' FROM LEFT(" + octets + "," + n + "))),2)";
        }
        WritePositions(Boundary, cuts, writer);
    }

    private static void WritePositions(Func<int, string> position, string alias, ISqlWriter writer)
    {
        var cuts = Enumerable.Range(1, 7);
        string fields = string.Join(",", cuts.Select(i => $"c{i} BIGINT PATH '$[{i - 1}]'"));
        writer.Write(" CROSS JOIN JSON_TABLE(JSON_ARRAY(" + string.Join(",", cuts.Select(position)) +
            "),'$' COLUMNS(" + fields + ")) AS " + alias);
    }

    private static string DecodeEscapes(string word, bool mysql)
    {
        // Work on complete bytes. The leading colon makes every occurrence of
        // :5C an actual backslash, even beside a byte whose low nibble is five.
        string group(int n) => mysql ? "'$" + n + "'" : "CONCAT(CHAR(92),'" + n + "')";
        string marked = "REGEXP_REPLACE(HEX(" + word + "),'(..)',CONCAT(':'," + group(1) + "))";
        marked = "REPLACE(" + marked + ",':5C:5C','~5C')";
        marked = "REGEXP_REPLACE(" + marked + ",':5C:3([0-3]):3([0-7]):3([0-7])'," +
            "CONCAT('@'," + group(1) + "," + group(2) + "," + group(3) + ",'!'))";
        // For an octal ABC the high nibble is 4*A + B/2 and the low nibble
        // is 8*(B mod 2) + C. Punctuation cannot collide with the input hex.
        for (int high = 0; high < 4; high++)
            for (int mid = 0; mid < 8; mid++)
                marked = FormattableString.Invariant($"REPLACE({marked},'@{high}{mid}','~{4 * high + mid / 2:X}{(mid % 2 == 0 ? "+" : "-")}')");
        for (int low = 0; low < 8; low++)
            marked = FormattableString.Invariant($"REPLACE(REPLACE({marked},'+{low}!','{low:X}'),'-{low}!','{8 + low:X}')");
        // An unconsumed backslash poisons UNHEX; it must select ON ERROR.
        return "UNHEX(REPLACE(REPLACE(REPLACE(" + marked + ",':5C','?'),':',''),'~',''))";
    }
}
