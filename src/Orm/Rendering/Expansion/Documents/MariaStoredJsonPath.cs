namespace Korda.Orm;

internal static class MariaStoredJsonPath
{
    internal static void WriteSources(SqlNode document, ColumnNode path, bool wrapped, string prefix, ISqlWriter writer)
    {
        var field = (ColumnNode)document;
        var table = MySqlStoredJsonPath.Table(field, path, writer)!;
        writer.Write("JSON_TABLE(CASE WHEN ");
        writer.Visit(field, 0);
        writer.Write(" IS NOT NULL THEN COALESCE(");
        WriteSelection(table, field, path, false, false, writer);
        writer.Write(",0) END,'$' COLUMNS(present BIGINT PATH '$')) AS " + prefix + "status CROSS JOIN JSON_TABLE(COALESCE(");
        WriteSelection(table, field, path, true, wrapped, writer);
        writer.Write(",'null'),'$' COLUMNS(v JSON PATH '$')) AS " + prefix + "j");
    }

    private static void WriteSelection(TableNode table, ColumnNode field, ColumnNode path, bool value, bool wrapped, ISqlWriter writer)
    {
        // No outer references inside WITH on MariaDB. Carry the original document and
        // selector through each walk. Equal rows always yield the same ordered sequence.
        string outer = ((RenderContext)writer).Scope.Relation(path.Relation).Segments[0];
        string ns = "kr";
        while (outer.StartsWith(ns, StringComparison.OrdinalIgnoreCase) ||
            table.Name.Segments[^1].StartsWith(ns, StringComparison.OrdinalIgnoreCase)) ns += "r";
        string source = ns + "base";
        string doc = source + "." + writer.Identifier(field.Name);
        string selector = source + "." + writer.Identifier(path.Name);
        string clean = "REGEXP_REPLACE(" + selector + ",'^[[:space:]]+|[[:space:]]+$','')";
        string raw = ns + "raw", walk = ns + "walk", done = ns + "done", chosen = ns + "chosen";
        string budget = "1+LENGTH(" + selector + ")-LENGTH(REPLACE(REPLACE(" + selector + ",'.',''),'[',''))<=@@max_recursive_iterations";
        writer.Write("(WITH RECURSIVE " + raw + " AS (SELECT ROW_NUMBER() OVER() AS id," + doc + " AS original," +
            selector + " AS selector," + clean + " AS path FROM " + writer.Identifier(table.Name) + " AS " + source +
            " WHERE " + doc + " IS NOT NULL AND " + MySqlStoredJsonPath.Valid(selector, false) + " AND " + budget + ")," +
            walk + "(id,original,selector,v,tail,strict_mode,ord) AS (SELECT id,original,selector,original," +
            "SUBSTRING(path,LOCATE('$',path)+1),LOWER(LEFT(path,6))='strict',CAST('' AS CHAR(1024) CHARACTER SET ascii) FROM " + raw);

        // Read one token and descend one level in the same recursive row. Independent
        // reads of the base table are never joined on an unordered row number.
        const string size = "CASE WHEN LEFT(w.tail,1)='[' THEN LOCATE(']',w.tail) ELSE " +
            "LENGTH(SUBSTRING_INDEX(REPLACE(SUBSTRING(w.tail,2),'[','.'),'.',1))+1 END";
        const string arg = "SUBSTRING(w.tail,2,(" + size + ")-IF(LEFT(w.tail,1)='[',2,1))";
        const string unwrap = "LEFT(w.tail,1)='.' AND NOT w.strict_mode AND JSON_TYPE(w.v)='ARRAY'";
        writer.Write(" UNION ALL SELECT w.id,w.original,w.selector,CASE WHEN LEFT(w.tail,1)='.' AND JSON_TYPE(h.obj)='OBJECT' THEN " +
            "(SELECT COALESCE(k.v,'null') FROM JSON_TABLE(CASE WHEN JSON_TYPE(h.obj)='OBJECT' AND JSON_LENGTH(h.obj)>0 " +
            "THEN JSON_OBJECT_TO_ARRAY(h.obj) ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k " +
            "WHERE CONVERT(k.label USING binary)=CONVERT(" + arg + " USING binary) ORDER BY k.n DESC LIMIT 1) " +
            "WHEN LEFT(w.tail,1)='[' AND JSON_TYPE(w.v)='ARRAY' THEN JSON_EXTRACT(w.v,CONCAT('$['," + arg + ",']')) " +
            "WHEN LEFT(w.tail,1)='[' AND NOT w.strict_mode AND " + arg + "='0' THEN w.v END," +
            "SUBSTRING(w.tail,(" + size + ")+1),w.strict_mode,CASE WHEN " + unwrap +
            " THEN CONCAT(w.ord,LPAD(HEX(e.n),8,'0')) ELSE w.ord END FROM " + walk + " AS w JOIN JSON_TABLE(CASE WHEN " +
            unwrap + " THEN w.v ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,element JSON PATH '$')) AS e " +
            "JOIN JSON_TABLE(COALESCE(CASE WHEN " + unwrap + " THEN e.element ELSE w.v END,'null'),'$' COLUMNS(obj JSON PATH '$')) AS h " +
            "WHERE w.tail<>'' AND w.v IS NOT NULL)," + done + " AS (SELECT id,original,selector,v," +
            "ROW_NUMBER() OVER(PARTITION BY id ORDER BY ord) AS pos,COUNT(*) OVER(PARTITION BY id) AS n," +
            "MAX(v IS NULL) OVER(PARTITION BY id) AS bad FROM " + walk + " WHERE (tail='' AND v IS NOT NULL) OR (strict_mode AND v IS NULL))");

        if (value && wrapped)
        {
            string fold = ns + "fold";
            const string item = "JSON_COMPACT(COALESCE(v,'null'))";
            writer.Write("," + fold + "0 AS (SELECT id,CASE WHEN pos=1 THEN original END AS original," +
                "CASE WHEN pos=1 THEN selector END AS selector,pos-1 AS pos," + item + " AS raw,OCTET_LENGTH(" + item + ") AS needed FROM " +
                done + " WHERE n>1 AND bad=0)");
            MariaJsonColumnMembers.WriteFold(fold, "@@max_allowed_packet-2", true, writer, retainSelector: true);
            writer.Write("," + chosen + " AS (SELECT original,selector,v AS result,FALSE AS packed FROM " + done + " WHERE n=1 AND bad=0 " +
                "UNION ALL SELECT original,selector,CONCAT('[',raw,']') AS result,TRUE AS packed FROM " + fold + "30)");
        }
        else
            writer.Write("," + chosen + " AS (SELECT original,selector," + (value ? "v" : "IF(bad=1,-1,n)") +
                " AS result FROM " + done + " WHERE " + (value ? "n=1 AND bad=0" : "pos=1") + ")");
        string result = chosen + ".result";
        if (value && wrapped)
        {
            // MariaDB can expand a compact array while serializing JSON_QUERY. Check
            // that final representation for this row, after resolving its exact inputs.
            result = "CASE WHEN " + chosen + ".packed AND COALESCE(OCTET_LENGTH(JSON_EXTRACT(" + result +
                ",'$')),0) NOT BETWEEN 1 AND @@max_allowed_packet THEN (SELECT n FROM " +
                "(SELECT 1 AS n UNION ALL SELECT 2) AS overflow WHERE " + chosen + ".packed) ELSE " + result + " END";
        }
        writer.Write(" SELECT " + result + " FROM " + chosen + " WHERE CONVERT(" + chosen +
            ".original USING binary)=CONVERT(" + MySqlStoredJsonPath.Column(field, writer) + " USING binary) AND CONVERT(" + chosen +
            ".selector USING binary)=CONVERT(" + MySqlStoredJsonPath.Column(path, writer) + " USING binary) LIMIT 1)");
    }
}
