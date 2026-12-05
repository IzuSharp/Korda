namespace Korda.Orm;

internal static class MySqlBoundIndexRange
{
    // The running element joins one bounds row for each input. A SQL NULL length
    // marks an ordinary member, wildcard, method or point subscript.
    internal const string Active = "rb.n IS NOT NULL";
    private const string Invalid = "(JSON_TYPE(w.v)<>'ARRAY' OR rb.lo<0 OR rb.hi>=rb.n OR rb.lo>rb.hi)";

    internal static string CanExpand(string strict) => "(" + Active + " AND rb.lo<rb.hi AND NOT (" + strict + " AND " + Invalid + "))";

    internal static string Value(string strict) =>
        "CASE WHEN " + strict + " AND " + Invalid + " THEN NULL WHEN JSON_TYPE(w.v)<>'ARRAY' THEN w.v " +
        "WHEN rb.lo=rb.hi THEN JSON_EXTRACT(w.v,CONCAT('$[',GREATEST(0,rb.lo),']')) ELSE COALESCE(e.element,'null') END";

    internal static string Keep(string strict) =>
        "(rb.n IS NULL OR (" + strict + " AND " + Invalid + ") OR " +
        "(rb.lo=rb.hi AND rb.lo>=0 AND rb.lo<rb.n) OR (rb.lo<rb.hi AND e.n-1 BETWEEN rb.lo AND rb.hi))";

    // Each four-byte binary ordinal covers every position in a legal packet. A
    // list adds its source ordinal before the element ordinal, preserving repeats.
    internal static string Ordinal(string expand) =>
        "CONCAT(w.ord,IF(rb.is_list=1,UNHEX(LPAD(HEX(li.n),8,'0')),''),IF(" +
        expand + ",UNHEX(LPAD(HEX(e.n),8,'0')),''))";

    // A CHAR cast with a binary character set pads the empty seed on MariaDB.
    // A typed JSON_TABLE column supplies an empty variable-length binary value.
    internal const string OrderSeed = """ CROSS JOIN JSON_TABLE('[""]','$[*]' COLUMNS(ord LONGBLOB PATH '$')) AS order_seed """;

    internal static string OrderBy(string rows, bool stored, string scope = "")
    {
        // MariaDB filesort may compare only the first max_sort_length bytes of a
        // BLOB. Break ties beyond this prefix by comparing the complete keys.
        string sameInput = stored ? "CONVERT(b.original USING binary)=CONVERT(f.original USING binary) AND " +
            "CONVERT(b.selector USING binary)=CONVERT(f.selector USING binary) AND " : "";
        return "f.ord,CASE WHEN OCTET_LENGTH(f.ord)>@@max_sort_length THEN (SELECT COUNT(*) FROM " + rows +
            " AS b WHERE " + scope + sameInput + "LEFT(b.ord,@@max_sort_length)=LEFT(f.ord,@@max_sort_length) AND b.ord<f.ord) ELSE 0 END";
    }

    internal static string Join(string argument, string bracket)
    {
        const string length = "CASE WHEN JSON_TYPE(w.v)='ARRAY' THEN CAST(JSON_LENGTH(w.v) AS SIGNED) ELSE 1 END";
        string list = "(" + bracket + " AND LOCATE(','," + argument + ")>0)";
        string commas = "OCTET_LENGTH(" + argument + ")-OCTET_LENGTH(REPLACE(" + argument + ",',',''))";
        // Two bytes per alternative plus delimiters never exceed the byte length
        // of the valid input path. Only ordinals are transported through JSON_TABLE.
        string sequence = "CASE WHEN " + list + " THEN COALESCE(CONCAT('[',REPEAT('0,'," + commas + "),'0]')," +
            "'KORDA_JSON_SUBSCRIPT_SEQUENCE_LIMIT') ELSE '[0]' END";
        string term = "SUBSTRING_INDEX(SUBSTRING_INDEX(" + argument + ",',',li.n),',',-1)";
        string first = "SUBSTRING_INDEX(LOWER(" + term + "),'to',1)";
        string last = "SUBSTRING_INDEX(LOWER(" + term + "),'to',-1)";
        return " JOIN JSON_TABLE(" + sequence + ",'$[*]' COLUMNS(n FOR ORDINALITY)) AS li " +
            "JOIN JSON_TABLE(CASE WHEN " + list + " OR (" + bracket + " AND LOCATE('to',LOWER(" + argument + "))>0) THEN JSON_ARRAY(" +
            length + "," + Position(first) + "," + Position(last) + ",IF(" + list + ",1,0)) ELSE '[null,null,null,0]' END," +
            "'$' COLUMNS(n BIGINT PATH '$[0]',lo BIGINT PATH '$[1]',hi BIGINT PATH '$[2]',is_list INT PATH '$[3]')) AS rb ";

        static string Position(string token)
        {
            string offset = "COALESCE(CAST(NULLIF(REGEXP_SUBSTR(" + token + ",'[0-9]+'),'') AS SIGNED),0)";
            return "CASE WHEN LOCATE('last'," + token + ")>0 THEN (" + length + ")-1-" + offset +
                " WHEN LOCATE('-'," + token + ")>0 THEN -" + offset + " ELSE " + offset + " END";
        }
    }
}
