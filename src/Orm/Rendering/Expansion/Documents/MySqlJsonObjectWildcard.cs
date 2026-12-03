namespace Korda.Orm;

internal static class MySqlJsonObjectWildcard
{
    internal static bool? Root(string path)
    {
        var text = path.AsSpan().Trim(" \t\r\n".AsSpan());
        int split = text.IndexOfAny(" \t\r\n");
        bool strict = split > 0 && text[..split].Equals("strict", StringComparison.OrdinalIgnoreCase);
        if (strict || split > 0 && text[..split].Equals("lax", StringComparison.OrdinalIgnoreCase))
            text = SqlJsonSubscripts.TrimStart(text[split..]);
        return text.SequenceEqual("$.*") ? strict : null;
    }

    internal static void Write(SqlNode document, bool strict, bool wrapped, ISqlWriter writer, bool keepNumberText = false)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write(!mysql && wrapped ? "(WITH RECURSIVE " : "(WITH ");
        writer.Write("d AS (SELECT doc FROM JSON_TABLE(");
        if (mysql) writer.Write("CAST(");
        MySqlJsonScalarText.Input(document, writer, keepNumberText);
        if (mysql) writer.Write(" AS JSON)");
        writer.Write(", '$' COLUMNS(doc JSON PATH '$')) AS j), objects AS (" +
            "SELECT 0 AS i,doc AS v FROM d WHERE JSON_TYPE(doc)='OBJECT'");
        if (!strict)
            writer.Write(" UNION ALL SELECT e.i,e.v FROM d JOIN JSON_TABLE(CASE WHEN JSON_TYPE(d.doc)='ARRAY' THEN d.doc " +
                "ELSE JSON_ARRAY() END,'$[*]' COLUMNS(i FOR ORDINALITY,v JSON PATH '$')) AS e WHERE JSON_TYPE(e.v)='OBJECT'");
        writer.Write(")");
        if (mysql)
        {
            // Binary JSON retains the last equal key and visits its keys by byte length and bytes.
            writer.Write(", hits AS (SELECT COALESCE(SUM(JSON_LENGTH(v)),0) AS n FROM objects) " +
                "SELECT ");
            Count(strict, writer);
            writer.Write(" AS present, CASE WHEN hits.n=1 THEN (SELECT CASE WHEN " +
                "COALESCE(OCTET_LENGTH(JSON_EXTRACT(o.v,CONCAT('$.',JSON_QUOTE(JSON_UNQUOTE(JSON_EXTRACT(JSON_KEYS(o.v),'$[0]')))))),0) " +
                "NOT BETWEEN 1 AND @@max_allowed_packet THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS oversize WHERE JSON_LENGTH(o.v)=1) " +
                "ELSE JSON_EXTRACT(o.v,CONCAT('$.',JSON_QUOTE(JSON_UNQUOTE(JSON_EXTRACT(JSON_KEYS(o.v),'$[0]'))))) END " +
                "FROM objects AS o WHERE JSON_LENGTH(o.v)=1 LIMIT 1)");
            if (wrapped)
            {
                writer.Write(" WHEN hits.n>1 THEN CASE WHEN COALESCE(OCTET_LENGTH(");
                NativeItems(writer);
                writer.Write("),0) NOT BETWEEN 1 AND @@max_allowed_packet THEN " +
                    "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS oversize WHERE hits.n>1) ELSE ");
                NativeItems(writer);
                writer.Write(" END");
            }
            writer.Write(" END AS v FROM d CROSS JOIN hits)");
            return;
        }

        // MariaDB preserves input order and duplicate names. A one-member object can feed
        // JSON_TABLE directly without expanding an intermediate array of key/value pairs.
        writer.Write(", expected AS (SELECT COALESCE(SUM(JSON_LENGTH(v)),0) AS n FROM objects), " +
            "entries AS (SELECT o.i,k.j,k.name,k.v FROM objects AS o " +
            "JOIN JSON_TABLE(CASE WHEN JSON_LENGTH(o.v)>1 THEN JSON_OBJECT_TO_ARRAY(o.v) ELSE JSON_ARRAY() END, " +
            "'$[*]' COLUMNS(j FOR ORDINALITY,name LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k " +
            "UNION ALL SELECT o.i,1 AS j,NULL AS name,k.v FROM objects AS o " +
            "JOIN JSON_TABLE(CASE WHEN JSON_LENGTH(o.v)=1 THEN o.v ELSE JSON_OBJECT() END,'$.*' COLUMNS(v JSON PATH '$')) AS k), " +
            "ranked AS (SELECT entries.*, COUNT(*) OVER (PARTITION BY i,BINARY name) AS copies, " +
            "ROW_NUMBER() OVER (PARTITION BY i,BINARY name ORDER BY j DESC) AS chosen FROM entries), " +
            "items AS (SELECT ranked.*,ROW_NUMBER() OVER (ORDER BY i,j) AS original_position, " +
            "ROW_NUMBER() OVER (ORDER BY i,OCTET_LENGTH(name),BINARY name) AS json_position FROM ranked WHERE chosen=1), " +
            "hits AS (SELECT COUNT(*) AS n, MAX(v) AS one_v, COALESCE(MAX(copies),0) AS copies, " +
            "COALESCE(SUM(copies),0) AS seen, COALESCE(MAX(original_position<>json_position),0) AS reordered FROM items)");
        if (wrapped)
            writer.Write(", sizes AS (SELECT SUM(OCTET_LENGTH(JSON_COMPACT(COALESCE(v,'null'))))+COUNT(*)+1 AS needed " +
                "FROM items CROSS JOIN hits WHERE hits.n>1 AND (hits.copies>1 OR hits.reordered<>0)), " +
                "packed AS (SELECT JSON_ARRAYAGG(JSON_EXTRACT(COALESCE(v,'null'),'$') ORDER BY json_position) AS vals " +
                "FROM items CROSS JOIN sizes WHERE sizes.needed<=LEAST(@@max_allowed_packet,@@group_concat_max_len)), " +
                // A small group_concat_max_len can be below the legal result size. Build the
                // compact JSON from the verified ordered values without truncating any token.
                "pieces(idx,raw) AS (SELECT 0,CASE WHEN d.doc IS NULL THEN d.doc ELSE '[' END FROM d CROSS JOIN sizes " +
                "WHERE sizes.needed>@@group_concat_max_len AND sizes.needed<=@@max_allowed_packet UNION ALL " +
                "SELECT idx+1,CONCAT(raw,IF(idx=0,'',','),JSON_COMPACT(COALESCE(items.v,'null'))) " +
                "FROM pieces JOIN items ON items.json_position=idx+1)");
        writer.Write(" SELECT CASE WHEN hits.seen<>expected.n THEN " +
            "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS incomplete WHERE hits.seen<>expected.n) ELSE ");
        Count(strict, writer);
        writer.Write(" END AS present, CASE WHEN hits.n=1 THEN hits.one_v ");
        if (wrapped)
        {
            writer.Write("WHEN hits.n>1 AND hits.copies=1 AND hits.reordered=0 THEN ");
            NativeItems(writer);
            writer.Write(" WHEN hits.n>1 THEN CASE WHEN sizes.needed BETWEEN @@group_concat_max_len+1 AND @@max_allowed_packet " +
                "THEN (SELECT CONCAT(raw,']') FROM pieces WHERE idx=hits.n) WHEN sizes.needed>@@max_allowed_packet OR " +
                "COALESCE(JSON_LENGTH(packed.vals),0)<>hits.n THEN " +
                "(SELECT NULL FROM (SELECT 1 UNION ALL SELECT 2) AS too_large WHERE hits.n>1) ELSE packed.vals END ");
        }
        writer.Write("END AS v FROM d CROSS JOIN hits CROSS JOIN expected");
        if (wrapped) writer.Write(" CROSS JOIN sizes CROSS JOIN packed");
        writer.Write(")");
    }

    private static void Count(bool strict, ISqlWriter writer)
    {
        if (strict) writer.Write("CASE WHEN COALESCE(JSON_TYPE(d.doc),'NULL')<>'OBJECT' THEN -1 ELSE hits.n END");
        else writer.Write("hits.n");
    }

    private static void NativeItems(ISqlWriter writer) =>
        writer.Write("CASE WHEN JSON_TYPE(d.doc)='OBJECT' THEN JSON_EXTRACT(d.doc,'$.*') ELSE JSON_EXTRACT(d.doc,'$[*].*') END");
}
