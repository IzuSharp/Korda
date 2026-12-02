namespace Korda.Orm;

internal static class MySqlJsonMemberWriter
{
    internal sealed record Selection(string Name, bool Strict);

    internal static Selection? RootMember(string text)
    {
        ReadOnlySpan<char> path = text.AsSpan().Trim(" \t\r\n".AsSpan());
        int split = path.IndexOfAny(" \t\r\n");
        bool strict = split > 0 && path[..split].Equals("strict", StringComparison.OrdinalIgnoreCase);
        if (strict || split > 0 && path[..split].Equals("lax", StringComparison.OrdinalIgnoreCase))
            path = SqlJsonSubscripts.TrimStart(path[split..]);
        if (!path.StartsWith("$.") || path.Length < 3 || !(char.IsAsciiLetter(path[2]) || path[2] == '_')) return null;
        foreach (char c in path[3..])
            if (!char.IsAsciiLetterOrDigit(c) && c != '_') return null;
        return new(path[2..].ToString(), strict);
    }

    internal static void Write(SqlNode document, Selection member, bool wrapMultiple, ISqlWriter writer)
    {
        if (writer.Profile.Family == DatabaseFamily.MariaDb)
        {
            WriteMaria(document, member, wrapMultiple, writer);
            return;
        }
        string key = member.Name;
        writer.Write("(SELECT CASE ");
        if (member.Strict) StrictError(member, writer);
        else writer.Write("WHEN JSON_TYPE(d.v)='ARRAY' THEN COALESCE(JSON_EXTRACT(d.v,'$[*]." + key + "'),JSON_ARRAY()) ");
        writer.Write("WHEN JSON_CONTAINS_PATH(d.v,'one','$." + key + "') THEN JSON_ARRAY(JSON_EXTRACT(d.v,'$." + key +
            "')) ELSE JSON_ARRAY() END FROM JSON_TABLE(CAST(");
        writer.Visit(document, 0);
        writer.Write(" AS JSON), '$' COLUMNS(v JSON PATH '$')) AS d)");
    }

    private static void StrictError(Selection member, ISqlWriter writer) =>
        writer.Write("WHEN COALESCE(JSON_TYPE(d.v),'NULL')<>'OBJECT' OR COALESCE(JSON_CONTAINS_PATH(d.v,'one','$." +
            member.Name + "'),0)=0 THEN JSON_OBJECT() ");

    private static void WriteMaria(SqlNode document, Selection member, bool wrapMultiple, ISqlWriter writer)
    {
        // MariaDB preserves duplicate names. Rank each object's matching members by
        // physical ordinal and keep the last one before checking scalar cardinality.
        writer.Write("(WITH d AS (SELECT j.v FROM JSON_TABLE(");
        writer.Visit(document, 0);
        writer.Write(", '$' COLUMNS(v JSON PATH '$')) AS j), m AS (SELECT e.i,k.v, " +
            "COUNT(*) OVER (PARTITION BY e.i) AS copies, ROW_NUMBER() OVER (PARTITION BY e.i ORDER BY k.j DESC) AS r FROM d " +
            "JOIN JSON_TABLE(CASE WHEN JSON_TYPE(d.v)='ARRAY' THEN d.v ELSE JSON_ARRAY(JSON_EXTRACT(d.v,'$')) END," +
            " '$[*]' COLUMNS(i FOR ORDINALITY, item JSON PATH '$')) AS e " +
            "JOIN JSON_TABLE(CASE WHEN JSON_TYPE(e.item)='OBJECT' THEN JSON_OBJECT_TO_ARRAY(e.item) ELSE JSON_ARRAY() END," +
            " '$[*]' COLUMNS(j FOR ORDINALITY, name LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k " +
            "ON BINARY k.name=BINARY '" + member.Name + "'), hits AS (SELECT COUNT(*) AS n, MAX(v) AS one_v, MAX(copies) AS copies FROM m WHERE r=1)");
        if (wrapMultiple)
            writer.Write(", packed AS (SELECT SUM(OCTET_LENGTH(JSON_COMPACT(COALESCE(v,'null'))))+COUNT(*)+1 AS needed, " +
                "JSON_ARRAYAGG(JSON_EXTRACT(COALESCE(v,'null'),'$') ORDER BY i) AS all_v " +
                "FROM m CROSS JOIN hits WHERE r=1 AND hits.n>1 AND hits.copies>1)");
        writer.Write(" SELECT CASE ");
        if (member.Strict) StrictError(member, writer);
        writer.Write("WHEN hits.n=0 THEN JSON_ARRAY() WHEN hits.n=1 THEN JSON_ARRAY(JSON_EXTRACT(COALESCE(hits.one_v,'null'),'$')) ");
        if (wrapMultiple)
            writer.Write("WHEN hits.copies=1 THEN JSON_EXTRACT(d.v,'$[*]." + member.Name + "') " +
                "WHEN packed.needed>LEAST(@@group_concat_max_len,@@max_allowed_packet) OR " +
                "COALESCE(JSON_LENGTH(packed.all_v),0)<>hits.n THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS oversize WHERE hits.n>1) ELSE packed.all_v ");
        else writer.Write("ELSE JSON_ARRAY(NULL,NULL) ");
        writer.Write("END FROM d CROSS JOIN hits");
        if (wrapMultiple) writer.Write(" CROSS JOIN packed");
        writer.Write(")");
    }
}
