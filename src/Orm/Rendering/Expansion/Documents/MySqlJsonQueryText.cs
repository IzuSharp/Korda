using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonQueryText
{
    internal static string Quote(string text, bool mysql)
    {
        string quoted = "JSON_QUOTE(" + text + ")";
        if (mysql) return quoted;
        // MariaDB uses uppercase hex in control escapes. Restrict the rewrite to
        // genuine JSON escapes, preserving literal backslashes followed by u001B.
        foreach (char hex in "ABCDEF")
        {
            string pattern = "REPLACE('(?-i)(?<!##)((?:####)*##u00[01])" + hex + "','#',CHAR(92))";
            quoted = "REGEXP_REPLACE(" + quoted + "," + pattern + ",CONCAT(CHAR(92),'1" +
                char.ToLowerInvariant(hex) + "'))";
        }
        return quoted;
    }

    internal static void WriteRows(int? width, bool encoded, ISqlWriter writer, MariaJsonQueryTextSource? source = null)
    {
        string scope = source is null ? "0" : "s.scope_id";
        string inputs = source?.SelectedRows ?? "selected";
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        string? limit = width?.ToString(CultureInfo.InvariantCulture);
        const string seed = """ CROSS JOIN JSON_TABLE('[""]','$[*]' COLUMNS(ord LONGBLOB PATH '$',txt LONGTEXT PATH '$',absent LONGBLOB PATH '$.missing')) AS seed """;
        const string rootFlag = "CASE WHEN s.raw IS NULL THEN -3 WHEN BINARY s.raw='@empty' THEN -1 WHEN BINARY s.raw='@error' THEN -2 ELSE 0 END";
        const string rootValue = "CASE WHEN s.raw IS NULL OR LEFT(s.raw,1)='@' THEN 'null' ELSE s.raw END";
        if (mysql)
        {
            // Binary JSON has already removed duplicate keys and orders each object
            // by key byte length and bytes. Preserve that order while traversing it.
            writer.Write(",nodes(scope_id,location,prefix,flag,raw) AS (SELECT " + scope + ",seed.ord,seed.txt," + rootFlag + "," + rootValue + " FROM " + inputs + " s" + seed +
                "UNION ALL " +
                "SELECT t.scope_id,CONCAT(t.location,UNHEX(LPAD(HEX(e.n),8,'0')))," +
                "CONCAT(IF(e.n=1,'',', '),IF(JSON_TYPE(t.raw)='OBJECT',CONCAT(e.raw,': '),'')),0," +
                "COALESCE(CASE WHEN JSON_TYPE(t.raw)='OBJECT' THEN JSON_EXTRACT(t.raw,CONCAT('$.',e.raw)) ELSE e.raw END,'null') " +
                "FROM nodes t JOIN JSON_TABLE(CASE JSON_TYPE(t.raw) WHEN 'OBJECT' THEN JSON_KEYS(t.raw) " +
                "WHEN 'ARRAY' THEN t.raw ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,raw JSON PATH '$')) AS e),");
        }
        else
        {
            // MariaDB preserves the written order and duplicate names. Select the
            // last equal key first, then order surviving siblings as PostgreSQL does.
            writer.Write(",tree(scope_id,id,parent,n,name,flag,raw) AS (SELECT " + scope + ",seed.ord,seed.absent,0,NULLIF(seed.txt,seed.txt)," +
                "CASE WHEN s.raw IS NOT NULL AND LEFT(s.raw,1)<>'@' AND JSON_DEPTH(s.raw)>@@max_recursive_iterations THEN -4 ELSE " + rootFlag + " END," +
                "CASE WHEN s.raw IS NOT NULL AND LEFT(s.raw,1)<>'@' AND JSON_DEPTH(s.raw)>@@max_recursive_iterations THEN 'null' ELSE " + rootValue + " END " +
                "FROM " + inputs + " s" + seed + "UNION ALL " +
                "SELECT t.scope_id,CONCAT(t.id,UNHEX(LPAD(HEX(e.n),8,'0'))),t.id,e.n," +
                "CASE WHEN JSON_TYPE(t.raw)='OBJECT' THEN JSON_UNQUOTE(JSON_EXTRACT(e.raw,'$[0]')) END,0," +
                "COALESCE(CASE WHEN JSON_TYPE(t.raw)='OBJECT' THEN JSON_EXTRACT(e.raw,'$[1]') ELSE e.raw END,'null') " +
                "FROM tree t JOIN JSON_TABLE(CASE JSON_TYPE(t.raw) WHEN 'OBJECT' THEN JSON_OBJECT_TO_ARRAY(t.raw)" +
                " WHEN 'ARRAY' THEN t.raw ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,raw JSON PATH '$')) AS e)," +
                "winners AS (SELECT t.* FROM tree t WHERE t.name IS NULL OR NOT EXISTS (SELECT 1 FROM tree newer " +
                "WHERE newer.scope_id=t.scope_id AND newer.parent=t.parent AND BINARY newer.name=BINARY t.name AND newer.n>t.n))," +
                "ordered AS (SELECT w.*,ROW_NUMBER() OVER(PARTITION BY w.scope_id,w.parent ORDER BY " +
                "CASE WHEN w.name IS NULL THEN w.n ELSE OCTET_LENGTH(w.name) END,BINARY w.name," +
                "CASE WHEN OCTET_LENGTH(w.name)>@@max_sort_length THEN (SELECT COUNT(*) FROM winners other " +
                "WHERE other.scope_id=w.scope_id AND other.parent=w.parent AND OCTET_LENGTH(other.name)=OCTET_LENGTH(w.name) AND BINARY other.name<BINARY w.name) ELSE 0 END) AS position FROM winners w)," +
                "kept(scope_id,id,location,prefix) AS (SELECT scope_id,id,seed.ord,seed.txt FROM ordered" + seed + "WHERE parent IS NULL UNION ALL " +
                "SELECT c.scope_id,c.id,CONCAT(k.location,UNHEX(LPAD(HEX(c.position),8,'0')))," +
                "CONCAT(IF(c.position=1,'',', '),IF(c.name IS NULL,'',CONCAT(" + Quote("c.name", false) + ",': '))) FROM kept k JOIN ordered c ON c.scope_id=k.scope_id AND c.parent=k.id)," +
                "nodes AS (SELECT k.scope_id,k.location,k.prefix,t.flag,t.raw FROM kept k JOIN tree t ON t.scope_id=k.scope_id AND t.id=k.id),");
        }
        // Read each recursive node once. MySQL can fail to convert a
        // JSON_ARRAYAGG result when a UNION reopens the nodes CTE to close it.
        writer.Write("query_parts(scope_id,ord,flag,part) AS (SELECT t.scope_id," +
            "IF(edge.closing,CONCAT(t.location,UNHEX('FFFFFFFF')),t.location),t.flag," +
            "CASE WHEN edge.closing THEN IF(JSON_TYPE(t.raw)='ARRAY',']','}') ELSE " +
            "CONCAT(t.prefix,CASE JSON_TYPE(t.raw) WHEN 'ARRAY' THEN '[' WHEN 'OBJECT' THEN '{' ELSE ");
        // SQL NULL marks a conversion failure. Count it before concatenating pieces.
        MySqlJsonScalarText.Write("t.raw", encoded, 0, writer, () => writer.Write("NULL"), () => writer.Write("NULL"), serialize: true);
        writer.Write(" END) END FROM nodes t CROSS JOIN (SELECT FALSE AS closing UNION ALL SELECT TRUE) AS edge " +
            "WHERE NOT edge.closing OR JSON_TYPE(t.raw) IN ('ARRAY','OBJECT'))," +
            "qfold0 AS (SELECT f.scope_id,ROW_NUMBER() OVER(PARTITION BY f.scope_id ORDER BY " +
            (mysql ? "CAST(f.ord AS BINARY(404))" : MySqlBoundIndexRange.OrderBy("query_parts", false, "b.scope_id=f.scope_id AND ")) + ")-1 AS pos," +
            "f.part AS raw,f.flag,CHAR_LENGTH(f.part) AS chars,OCTET_LENGTH(f.part) AS bytes,f.part IS NULL AS bad FROM query_parts f)");
        // Eight adjacent pieces become one ordered group per level. At one
        // character per piece, ten levels cover every result in a 1 GiB packet.
        // The SQL stays small enough to prepare without relying on GROUP_CONCAT.
        int bits = width is int max ? System.Numerics.BitOperations.Log2((uint)(max - 1)) + 1 : 30;
        int levels = width == 1 ? 0 : (bits + 2) / 3;
        string charColumn = width is null ? "" : "chars,";
        string charSum = width is null ? "" : "SUM(chars),";
        string fits = limit is null ? "" : " AND SUM(chars)<=" + limit;
        for (int level = 1; level <= levels; level++)
        {
            string previous = (level - 1).ToString(CultureInfo.InvariantCulture);
            string next = level.ToString(CultureInfo.InvariantCulture);
            writer.Write(",qfold" + next + "(scope_id,pos,raw,flag," + charColumn + "bytes,bad) AS (SELECT scope_id,pos DIV 8," +
                "IF(COUNT(raw)=COUNT(*)" + fits + " AND SUM(bytes)<=@@max_allowed_packet,CONCAT_WS(''");
            for (int position = 0; position < 8; position++)
                writer.Write(",MAX(IF(pos%8=" + position.ToString(CultureInfo.InvariantCulture) + ",raw,NULL))");
            writer.Write("),NULL),MIN(flag)," + charSum + "SUM(bytes),MAX(bad) FROM qfold" + previous + " GROUP BY scope_id,pos DIV 8)");
        }
        string totalChars = width is null ? "" : "SUM(chars) AS chars,";
        writer.Write(",totals AS (SELECT scope_id,MIN(flag) AS flag,MAX(bad) AS bad," + totalChars + "SUM(bytes) AS bytes,MAX(raw) AS raw " +
            "FROM qfold" + levels.ToString(CultureInfo.InvariantCulture) + " GROUP BY scope_id)");
    }

    internal static void Write(JsonConstructionNode node, int? width, bool encoded, ISqlWriter writer, MariaJsonQueryTextSource? source = null,
        bool binary = false, string prefix = "")
    {
        WriteRows(width, encoded, writer, source);
        string result = source?.ResultAlias ?? "totals";
        string tooLong = width is int max ? " OR chars>" + max.ToString(CultureInfo.InvariantCulture) : "";
        writer.Write(binary ? " SELECT CAST(CASE " : " SELECT CASE ");
        source?.CheckDocument(writer);
        writer.Write("WHEN flag IS NULL OR flag=-3 THEN NULL WHEN flag=-1 THEN ");
        Outcome(node.OnEmpty);
        writer.Write(" WHEN flag=-4 THEN ");
        Error();
        writer.Write(" WHEN flag=-2 OR bad" + tooLong + " THEN ");
        Outcome(node.OnError);
        writer.Write(" WHEN bytes>@@max_allowed_packet THEN ");
        Error();
        if (binary)
        {
            writer.Write(" ELSE COALESCE(");
            MySqlJsonBinary.WriteWord(result + ".raw", writer, prefix + "byteedges");
            writer.Write(",");
            Outcome(node.OnError);
            writer.Write(") END AS BINARY)");
        }
        else writer.Write(" ELSE " + result + ".raw END");
        writer.Write(" FROM totals" + (source is null ? "" : " AS " + result));
        if (binary) MySqlJsonBinary.WriteCuts(result + ".raw", writer, prefix + "bytequarters", prefix + "byteoffsets", prefix + "byteedges");
        source?.Match(writer);
        writer.Write(")");

        void Error() => writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS failed WHERE " + result + ".flag IS NOT NULL)");

        void Outcome(DocumentOutcome outcome)
        {
            switch (outcome.Policy)
            {
                case DocumentOnOutcome.Null or DocumentOnOutcome.Default: writer.Write("NULL"); break;
                case DocumentOnOutcome.Value:
                    if (width is int limit) MySqlJsonCharacter.Default(outcome.DefaultValue!, limit, "width_default", writer);
                    else writer.Visit(outcome.DefaultValue!, 0);
                    break;
                case DocumentOnOutcome.EmptyArray when width is null or >= 2: writer.Write("'[]'"); break;
                case DocumentOnOutcome.EmptyObject when width is null or >= 2: writer.Write("'{}'"); break;
                default: Error(); break;
            }
        }
    }
}
