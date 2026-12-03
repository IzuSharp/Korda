namespace Korda.Orm;

internal static class MySqlBoundIndexRange
{
    // The running element joins one bounds row for each input. A SQL NULL length
    // marks an ordinary member, wildcard, method or point subscript.
    internal const string Active = "rb.n IS NOT NULL";
    private const string Invalid = "(JSON_TYPE(w.v)<>'ARRAY' OR rb.lo<0 OR rb.hi>=rb.n OR rb.lo>rb.hi)";

    internal static string CanExpand(string strict) => "(" + Active + " AND NOT (" + strict + " AND " + Invalid + "))";

    internal static string Value(string strict) =>
        "CASE WHEN " + strict + " AND " + Invalid + " THEN NULL WHEN JSON_TYPE(w.v)='ARRAY' THEN COALESCE(e.element,'null') ELSE w.v END";

    internal static string Keep(string strict) =>
        "(rb.n IS NULL OR (" + strict + " AND " + Invalid + ") OR e.n-1 BETWEEN rb.lo AND rb.hi)";

    internal static string Join(string argument, string bracket)
    {
        const string length = "CASE WHEN JSON_TYPE(w.v)='ARRAY' THEN CAST(JSON_LENGTH(w.v) AS SIGNED) ELSE 1 END";
        string first = "SUBSTRING_INDEX(LOWER(" + argument + "),'to',1)";
        string last = "SUBSTRING_INDEX(LOWER(" + argument + "),'to',-1)";
        return " JOIN JSON_TABLE(CASE WHEN " + bracket + " AND LOCATE('to',LOWER(" + argument + "))>0 THEN JSON_ARRAY(" +
            length + "," + Position(first) + "," + Position(last) + ") ELSE '[null,null,null]' END," +
            "'$' COLUMNS(n BIGINT PATH '$[0]',lo BIGINT PATH '$[1]',hi BIGINT PATH '$[2]')) AS rb ";

        static string Position(string token)
        {
            string offset = "COALESCE(CAST(NULLIF(REGEXP_SUBSTR(" + token + ",'[0-9]+'),'') AS SIGNED),0)";
            return "CASE WHEN LOCATE('last'," + token + ")>0 THEN (" + length + ")-1-" + offset +
                " WHEN LOCATE('-'," + token + ")>0 THEN -" + offset + " ELSE " + offset + " END";
        }
    }
}
