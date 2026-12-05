namespace Korda.Orm;

// Both JSON_TABLE grammars require a literal PATH. Keep their row declarations fixed
// and walk the bound member names and array indices as data in the prepared statement.
internal static class MySqlBoundJsonPath
{
    internal static void Write(SqlNode document, SqlNode path, bool wrapped, ISqlWriter writer, bool keepNumberText = false, Action? writeInput = null, bool countUnitItems = false)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write("(WITH RECURSIVE ");
        if (mysql && keepNumberText)
        {
            writer.Write("supplied AS (SELECT CONCAT(CONVERT(");
            MySqlJsonScalarText.WriteDocumentText(document, writer, writeInput);
            writer.Write(" USING utf8mb4),REPEAT('',@@max_allowed_packet)) AS doc,");
            MySqlStoredJsonPath.WritePath(path, writer);
            writer.Write(" AS path LIMIT 1), tails AS (SELECT doc,path,REGEXP_REPLACE(SUBSTRING(path,LOCATE('$',path)+1)," +
                "'[[:space:]]+$','') tail FROM supplied), first_token AS (SELECT doc,path,tail,SUBSTRING(tail,2,(" +
                MySqlMemberIndexTokens.Width("tail") + ")-1) arg FROM tails), original_member AS (SELECT doc,path," +
                "CASE WHEN LEFT(tail,1)='.' AND RIGHT(arg,1)<>')' THEN " + MySqlMemberIndexTokens.NameValue("arg") +
                " END AS member_name,LEFT(tail,1)='.' AND RIGHT(arg,1)=')' AS method," +
                "LOWER(TRIM(arg)) LIKE 'type%' AS type_method FROM first_token), raw AS (SELECT ");
            // A root item method only observes the container kind (or the array length for size).
            // Avoid expanding unrelated scalar tokens before a large object or array is classified.
            string input = "CASE WHEN original_member.method AND OCTET_LENGTH(original_member.doc)>@@max_allowed_packet DIV 2 " +
                "AND JSON_VALID(original_member.doc) THEN CASE WHEN REGEXP_LIKE(original_member.doc,'^[[:space:]]*[{]') THEN '{}' " +
                "WHEN original_member.type_method AND REGEXP_SUBSTR(original_member.doc,'[^[:space:]]')='[' THEN '[]' " +
                "ELSE original_member.doc END ELSE original_member.doc END";
            MySqlJsonScalarText.SelectedInput(input, "original_member.member_name", writer);
            writer.Write(" AS doc,original_member.path AS path FROM original_member LIMIT 1),");
        }
        else
        {
            writer.Write("raw AS (SELECT ");
            MySqlJsonScalarText.Input(document, writer, false, writeInput: writeInput);
            writer.Write(" AS doc,");
            MySqlStoredJsonPath.WritePath(path, writer);
            writer.Write(" AS path LIMIT 1),");
        }
        string limit = mysql ? "@@cte_max_recursion_depth" : "@@max_recursive_iterations";
        // MariaDB can truncate a recursive result and report only warning 1931.
        // Include the terminating pass so a partial walk cannot select ON EMPTY.
        writer.Write("d AS (SELECT j.doc,REGEXP_REPLACE(raw.path,'^[[:space:]]+|[[:space:]]+$','') AS path " +
            "FROM raw JOIN JSON_TABLE(raw.doc,'$' COLUMNS(doc JSON PATH '$')) AS j WHERE CASE WHEN " +
            MySqlMemberIndexTokens.Depth("raw.path") + "<=" + limit + " THEN TRUE ELSE " +
            "(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS depth_limit WHERE raw.path IS NOT NULL) END),");
        string length = MySqlMemberIndexTokens.Width("tail");
        writer.Write("tokens(i,tail,strict_mode) AS (SELECT 0,SUBSTRING(path,LOCATE('$',path)+1),LOWER(LEFT(path,6))='strict' FROM d " +
            "UNION ALL SELECT i+1,SUBSTRING(tail,(" + length + ")+1),strict_mode FROM tokens WHERE tail<>'')," +
            "parts AS (SELECT i,LEFT(tail,1) AS token,SUBSTRING(tail,2,(" + length + ")-IF(LEFT(tail,1)='[',2,1)) AS arg," +
            "strict_mode FROM tokens WHERE tail<>'')," +
            "steps AS (SELECT i,IF(token='.' AND RIGHT(arg,1)=')','(',token) AS kind,arg,strict_mode FROM parts),");
        string index = MySqlMemberIndexTokens.IndexToken("s.arg");
        const string wildcard = "(s.kind='[' AND LOCATE('*',s.arg)>0)";
        string expand = "(JSON_TYPE(w.v)='ARRAY' AND ((s.kind='.' AND NOT s.strict_mode) OR " + wildcard + " OR " + MySqlBoundIndexRange.CanExpand("s.strict_mode") + "))";
        // MariaDB may evaluate a correlated JSON_OBJECT_TO_ARRAY on the empty
        // object during recursion and raise 4038. An empty object has no members.
        string member = mysql ? "JSON_EXTRACT(h.obj," + MySqlMemberIndexTokens.NativeMemberPath("s.arg") + ")" :
            "(SELECT COALESCE(k.v,'null') FROM JSON_TABLE(CASE WHEN JSON_TYPE(h.obj)='OBJECT' AND JSON_LENGTH(h.obj)>0 " +
            "THEN JSON_OBJECT_TO_ARRAY(h.obj) ELSE '[]' END,'$[*]' " +
            "COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k " +
            "WHERE CONVERT(k.label USING binary)=CONVERT(" + MySqlMemberIndexTokens.NameValue("s.arg") + " USING binary) ORDER BY k.n DESC LIMIT 1)";
        writer.Write("walk(i,v,ord) AS (SELECT 0,COALESCE(d.doc,'null'),order_seed.ord FROM d" + MySqlBoundIndexRange.OrderSeed +
            "UNION ALL SELECT w.i+1,CASE WHEN s.kind='(' THEN " + MySqlJsonMemberChain.ItemMethod.BoundResult("w.v", "s.arg", "s.strict_mode", keepNumberText) +
            " WHEN s.kind='.' AND JSON_TYPE(h.obj)='OBJECT' THEN " + member +
            " WHEN " + MySqlBoundIndexRange.Active + " THEN " + MySqlBoundIndexRange.Value("s.strict_mode") +
            " WHEN " + wildcard + " THEN CASE WHEN JSON_TYPE(w.v)='ARRAY' THEN COALESCE(e.element,'null') WHEN NOT s.strict_mode THEN w.v END " +
            "WHEN s.kind='[' AND JSON_TYPE(w.v)='ARRAY' THEN JSON_EXTRACT(w.v,CONCAT('$['," + index + ",']')) " +
            " WHEN s.kind='[' AND NOT s.strict_mode AND (" + index + ") IN ('0','last','last-0') THEN w.v END," +
            MySqlBoundIndexRange.Ordinal(expand) + " " +
            "FROM walk AS w JOIN steps AS s ON w.i=s.i" + MySqlBoundIndexRange.Join("s.arg", "s.kind='['") + "JOIN JSON_TABLE(CASE WHEN " + expand +
            " THEN w.v ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,element JSON PATH '$')) AS e " +
            "JOIN JSON_TABLE(COALESCE(CASE WHEN " + expand + " THEN e.element ELSE w.v END,'null'),'$' COLUMNS(obj JSON PATH '$')) AS h " +
            "WHERE w.v IS NOT NULL AND " + MySqlBoundIndexRange.Keep("s.strict_mode") + "),finished_rows AS (SELECT w.ord,w.v FROM walk AS w " +
            "JOIN tokens AS t ON w.i=t.i WHERE (t.tail='' AND w.v IS NOT NULL) OR (t.strict_mode AND w.v IS NULL))," +
            "finished AS (SELECT " + (wrapped ? "ROW_NUMBER() OVER(ORDER BY " +
                (mysql ? "f.ord" : MySqlBoundIndexRange.OrderBy("finished_rows", false)) + ")" : "1") +
            " AS pos,f.v,f.v IS NULL AS bad FROM finished_rows AS f)");
        if (!mysql && wrapped) WriteMariaWrapped(writer);
        else MySqlJsonMemberChain.WriteResult("finished", wrapped, writer, countUnitItems);
    }
    private static void WriteMariaWrapped(ISqlWriter writer)
    {
        // A bound selector can find more members than max_recursive_iterations or
        // group_concat_max_len permits. The fixed-depth packet fold preserves every item.
        const string item = "JSON_COMPACT(COALESCE(v,'null'))";
        writer.Write(",hits AS (SELECT COUNT(*) AS n,COALESCE(MAX(bad),0) AS bad FROM finished)," +
            "fold0 AS (SELECT pos-1 AS pos," + item + " AS raw,OCTET_LENGTH(" + item + ") AS needed " +
            "FROM finished CROSS JOIN hits WHERE hits.n>1 AND hits.bad=0)");
        MariaJsonColumnMembers.WriteFold("fold", "@@max_allowed_packet-2", false, writer);
        const string array = "CONCAT('[',fold30.raw,']')";
        writer.Write(" SELECT IF(hits.bad=1,-1,hits.n) AS present,CASE WHEN hits.n=1 THEN (SELECT v FROM finished LIMIT 1) " +
            "WHEN hits.n>1 AND hits.bad=0 THEN (SELECT CASE WHEN OCTET_LENGTH(JSON_EXTRACT(" + array + ",'$')) " +
            "BETWEEN 1 AND @@max_allowed_packet THEN " + array + " ELSE " +
            "(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS overflow WHERE hits.n>1) END FROM fold30) END AS v FROM d CROSS JOIN hits)");
    }

}
