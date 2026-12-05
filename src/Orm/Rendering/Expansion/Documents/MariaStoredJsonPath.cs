namespace Korda.Orm;

internal static class MariaStoredJsonPath
{
    internal static void WriteSources(SqlNode document, SqlNode path, bool wrapped, string prefix, ISqlWriter writer, bool includeScalarText = false)
    {
        var table = MySqlStoredJsonPath.Table(document, path, writer)!;
        writer.Write("JSON_TABLE(CASE WHEN ");
        writer.Visit(document, 0);
        writer.Write(" IS NOT NULL THEN COALESCE(");
        WriteSelection(table, document, path, false, false, writer);
        writer.Write(",0) END,'$' COLUMNS(present BIGINT PATH '$')) AS " + prefix + "status CROSS JOIN JSON_TABLE(COALESCE(");
        WriteSelection(table, document, path, true, wrapped, writer);
        writer.Write(",'null'),'$' COLUMNS(v JSON PATH '$'" +
            (includeScalarText ? ",t LONGTEXT PATH '$' NULL ON ERROR" : "") + ")) AS " + prefix + "j");
    }

    internal static void WriteIntegerValue(TableNode table, ColumnNode document, ColumnNode path, ISqlWriter writer) =>
        WriteSelection(table, document, path, true, false, writer, integerValue: true);

    internal static void WriteDateOutcome(TableNode table, ParameterNode document, ColumnNode path, bool query, ISqlWriter writer) =>
        WriteSelection(table, document, path, false, false, writer, dateQuery: query);

    private static void WriteSelection(TableNode table, SqlNode document, SqlNode path, bool value, bool wrapped, ISqlWriter writer,
        bool integerValue = false, bool? dateQuery = null)
    {
        // No outer references inside WITH on MariaDB. Carry the original document and
        // selector through each walk. Equal rows always yield the same ordered sequence.
        var field = document as ColumnNode;
        var storedPath = path as ColumnNode;
        string outer = ((RenderContext)writer).Scope.Relation((storedPath ?? field!).Relation).Segments[0];
        string ns = "kr";
        while (outer.StartsWith(ns, StringComparison.OrdinalIgnoreCase) ||
            table.Name.Segments[^1].StartsWith(ns, StringComparison.OrdinalIgnoreCase)) ns += "r";
        string source = ns + "base";
        string doc = field is null ? ns + "input.doc" : source + "." + writer.Identifier(field.Name);
        string selector = storedPath is null ? ns + "input.path" : source + "." + writer.Identifier(storedPath.Name);
        string clean = "REGEXP_REPLACE(" + selector + ",'^[[:space:]]+|[[:space:]]+$','')";
        string raw = ns + "raw", walk = ns + "walk", rows = ns + "rows", done = ns + "done", chosen = ns + "chosen";
        string budget = MySqlMemberIndexTokens.Depth(selector) + "<=@@max_recursive_iterations";
        string original = field is null ? doc : "CASE WHEN JSON_VALID(" + doc + ") THEN " + doc + " END";
        writer.Write("(WITH RECURSIVE " + raw + " AS (SELECT ROW_NUMBER() OVER() AS id," + original + " AS original," +
            selector + " AS selector," + clean + " AS path FROM " + writer.Identifier(table.Name) + " AS " + source);
        if (field is null || storedPath is null)
        {
            writer.Write(" CROSS JOIN (SELECT ");
            if (field is null) writer.Visit(document, 0);
            else MySqlStoredJsonPath.WritePath(path, writer);
            writer.Write((field is null ? " AS doc" : " AS path") + " LIMIT 1) AS " + ns + "input");
        }
        // The recursive column inherits its anchor width. type() can return a JSON string longer than a small input.
        writer.Write(" WHERE " + original + " IS NOT NULL AND " + MySqlMemberIndexTokens.Valid(selector, false) + " AND " + budget + ")," +
            walk + "(id,original,selector,v,tail,strict_mode,ord) AS (SELECT id,original,selector,COALESCE(original,'\"boolean\"')," +
            "SUBSTRING(path,LOCATE('$',path)+1),LOWER(LEFT(path,6))='strict',order_seed.ord FROM " + raw + MySqlBoundIndexRange.OrderSeed);

        // Read one token and descend one level in the same recursive row. Independent
        // reads of the base table are never joined on an unordered row number.
        string size = MySqlMemberIndexTokens.Width("w.tail");
        string arg = "SUBSTRING(w.tail,2,(" + size + ")-IF(LEFT(w.tail,1)='[',2,1))";
        string index = MySqlMemberIndexTokens.IndexToken("SUBSTRING_INDEX(SUBSTRING(w.tail,2),']',1)");
        const string wildcard = "(LEFT(w.tail,1)='[' AND LOCATE('*',SUBSTRING_INDEX(w.tail,']',1))>0)";
        string method = "(LEFT(w.tail,1)='.' AND RIGHT(" + arg + ",1)=')')";
        string expand = "(JSON_TYPE(w.v)='ARRAY' AND ((LEFT(w.tail,1)='.' AND NOT " + method + " AND NOT w.strict_mode) OR " + wildcard + " OR " + MySqlBoundIndexRange.CanExpand("w.strict_mode") + "))";
        writer.Write(" UNION ALL SELECT w.id,w.original,w.selector,CASE WHEN " + method + " THEN " +
            MySqlJsonMemberChain.ItemMethod.BoundResult("w.v", arg, "w.strict_mode", false) + " WHEN LEFT(w.tail,1)='.' AND JSON_TYPE(h.obj)='OBJECT' THEN " +
            "(SELECT COALESCE(k.v,'null') FROM JSON_TABLE(CASE WHEN JSON_TYPE(h.obj)='OBJECT' AND JSON_LENGTH(h.obj)>0 " +
            "THEN JSON_OBJECT_TO_ARRAY(h.obj) ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,label LONGTEXT PATH '$[0]',v JSON PATH '$[1]')) AS k " +
            "WHERE CONVERT(k.label USING binary)=CONVERT(" + MySqlMemberIndexTokens.NameValue(arg) + " USING binary) ORDER BY k.n DESC LIMIT 1) " +
            "WHEN " + MySqlBoundIndexRange.Active + " THEN " + MySqlBoundIndexRange.Value("w.strict_mode") +
            " WHEN " + wildcard + " THEN CASE WHEN JSON_TYPE(w.v)='ARRAY' THEN COALESCE(e.element,'null') WHEN NOT w.strict_mode THEN w.v END " +
            "WHEN LEFT(w.tail,1)='[' AND JSON_TYPE(w.v)='ARRAY' THEN JSON_EXTRACT(w.v,CONCAT('$['," + index + ",']')) " +
            "WHEN LEFT(w.tail,1)='[' AND NOT w.strict_mode AND (" + index + ") IN ('0','last','last-0') THEN w.v END," +
            "SUBSTRING(w.tail,(" + size + ")+1),w.strict_mode," + MySqlBoundIndexRange.Ordinal(expand) +
            " FROM " + walk + " AS w" +
            MySqlBoundIndexRange.Join("SUBSTRING_INDEX(SUBSTRING(w.tail,2),']',1)", "LEFT(w.tail,1)='['") + "JOIN JSON_TABLE(CASE WHEN " +
            expand + " THEN w.v ELSE '[0]' END,'$[*]' COLUMNS(n FOR ORDINALITY,element JSON PATH '$')) AS e " +
            "JOIN JSON_TABLE(COALESCE(CASE WHEN " + expand + " THEN e.element ELSE w.v END,'null'),'$' COLUMNS(obj JSON PATH '$')) AS h " +
            "WHERE w.tail<>'' AND w.v IS NOT NULL AND " + MySqlBoundIndexRange.Keep("w.strict_mode") + ")," + rows +
            " AS (SELECT id,original,selector,v,ord FROM " + walk + " WHERE (tail='' AND v IS NOT NULL) OR (strict_mode AND v IS NULL))," +
            done + " AS (SELECT f.id,f.original,f.selector,f.v,ROW_NUMBER() OVER(PARTITION BY f.id ORDER BY " +
            MySqlBoundIndexRange.OrderBy(rows, true) + ") AS pos,COUNT(*) OVER(PARTITION BY f.id) AS n," +
            "MAX(f.v IS NULL) OVER(PARTITION BY f.id) AS bad FROM " + rows + " AS f)");

        if (dateQuery is bool query)
        {
            // Preserve the row id through date_input as its "present" key. Correlate
            // with the real outer selector only after materializing the shared walk.
            if (query)
            {
                string items = ns + "date_items";
                writer.Write("," + items + "(id,v) AS (SELECT id,v FROM " + done + " WHERE pos=1 AND bad=0 AND n=1 " +
                    "UNION ALL SELECT id,JSON_EXTRACT(v,'$[0]') FROM " + items + " WHERE JSON_TYPE(v)='ARRAY' AND JSON_LENGTH(v)=1)," +
                    ns + "frozen_words AS (SELECT id AS present,JSON_TYPE(v) AS kind,JSON_UNQUOTE(v) AS word FROM " + items +
                    " WHERE COALESCE(JSON_TYPE(v),'NULL')<>'ARRAY' OR JSON_LENGTH(v)<>1)");
            }
            else
            {
                writer.Write("," + ns + "frozen_words AS (SELECT id AS present,JSON_TYPE(v) AS kind,JSON_UNQUOTE(v) AS word FROM " +
                    done + " WHERE pos=1 AND bad=0 AND n=1)");
            }
            MySqlFrozenJsonDate.WriteSource(writer, query, ns);
            writer.Write("," + chosen + " AS (SELECT d.original,d.selector,CASE WHEN d.bad=1 OR d.n<>1 THEN 'error' " +
                (query ? "" : "WHEN JSON_TYPE(d.v)='NULL' THEN 'null' ") + "WHEN converted.kind='STRING' AND converted.item IS NOT NULL " +
                "AND NOT (" + MySqlJsonTemporal.InvalidDate("converted.item") + ") THEN converted.item ELSE 'error' END AS result " +
                "FROM " + done + " AS d LEFT JOIN " + ns + "date_input AS converted ON converted.present=d.id WHERE d.pos=1)");
        }
        else if (integerValue)
        {
            string digits = ns + "s";
            string position = ns + "f";
            string token = ns + "j";
            string whole = MariaJsonNumericDigits.WholeDigits(position);
            string fraction = "IF(" + position + ".dot=0,0," + position + ".width-" + position + ".dot)";
            string numbers = ns + "numbers";
            MySqlJsonNumericValueInput.WriteStoredRows(done, numbers, writer);
            writer.Write("," + chosen + " AS (SELECT " + token + ".original," + token + ".selector,CASE WHEN " +
                digits + ".sig IS NULL THEN NULL WHEN " + position + ".exp10>1073741823 OR " + fraction + ">" + position +
                ".exp10+16383 OR " + digits + ".sig<>'' AND " + whole + ">131072 THEN IF(" + token + ".raw_number,'overflow',NULL) " +
                "WHEN " + digits + ".sig<>'' AND (" + digits + ".more<>0 OR " + whole + ">65 OR " + whole +
                "<CHAR_LENGTH(TRIM(TRAILING '0' FROM " + digits + ".sig))) THEN 'overflow' ELSE " +
                MySqlJsonExactLiteral.DecimalText(ns) + " END AS result FROM " + numbers + " AS " + token);
            MariaJsonNumericDigits.WriteSelected(ns, writer, numericText: true);
            writer.Write(")");
        }
        else if (value && wrapped)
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
        var equal = new List<string>();
        if (field is not null) equal.Add(Matches("original", field));
        if (storedPath is not null) equal.Add(Matches("selector", storedPath));
        writer.Write(" SELECT " + result + " FROM " + chosen + " WHERE " + string.Join(" AND ", equal) + " LIMIT 1)");

        string Matches(string input, ColumnNode column) => "CONVERT(" + chosen + "." + input +
            " USING binary)=CONVERT(" + MySqlStoredJsonPath.Column(column, writer) + " USING binary)";
    }
}
