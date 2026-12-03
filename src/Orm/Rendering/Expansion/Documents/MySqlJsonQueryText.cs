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

    internal static void WriteRows(int? width, bool encoded, ISqlWriter writer)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        string? limit = width?.ToString(CultureInfo.InvariantCulture);
        const string seed = """ CROSS JOIN JSON_TABLE('[""]','$[*]' COLUMNS(ord LONGBLOB PATH '$',txt LONGTEXT PATH '$',absent LONGBLOB PATH '$.missing')) AS seed """;
        const string rootFlag = "CASE WHEN s.raw IS NULL THEN -3 WHEN BINARY s.raw='@empty' THEN -1 WHEN BINARY s.raw='@error' THEN -2 ELSE 0 END";
        const string rootValue = "CASE WHEN s.raw IS NULL OR LEFT(s.raw,1)='@' THEN 'null' ELSE s.raw END";
        if (mysql)
        {
            // Binary JSON has already removed duplicate keys and orders each object
            // by key byte length and bytes. Preserve that order while traversing it.
            writer.Write(",nodes(location,prefix,flag,raw) AS (SELECT seed.ord,seed.txt," + rootFlag + "," + rootValue + " FROM selected s" + seed +
                "UNION ALL " +
                "SELECT CONCAT(t.location,UNHEX(LPAD(HEX(e.n),8,'0')))," +
                "CONCAT(IF(e.n=1,'',', '),IF(JSON_TYPE(t.raw)='OBJECT',CONCAT(e.raw,': '),'')),0," +
                "COALESCE(CASE WHEN JSON_TYPE(t.raw)='OBJECT' THEN JSON_EXTRACT(t.raw,CONCAT('$.',e.raw)) ELSE e.raw END,'null') " +
                "FROM nodes t JOIN JSON_TABLE(CASE JSON_TYPE(t.raw) WHEN 'OBJECT' THEN JSON_KEYS(t.raw) " +
                "WHEN 'ARRAY' THEN t.raw ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,raw JSON PATH '$')) AS e),");
        }
        else
        {
            // MariaDB preserves the written order and duplicate names. Select the
            // last equal key first, then order surviving siblings as PostgreSQL does.
            writer.Write(",tree(id,parent,n,name,flag,raw) AS (SELECT seed.ord,seed.absent,0,NULLIF(seed.txt,seed.txt)," + rootFlag + "," + rootValue + " " +
                // MariaDB otherwise silently truncates the traversal and returns a
                // balanced but incomplete JSON value with only warning 1931.
                "FROM selected s" + seed + "WHERE CASE WHEN s.raw IS NULL OR LEFT(s.raw,1)='@' THEN TRUE " +
                "WHEN JSON_DEPTH(s.raw)<=@@max_recursive_iterations THEN TRUE ELSE " +
                "(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS depth_limit WHERE s.raw IS NOT NULL) END UNION ALL " +
                "SELECT CONCAT(t.id,UNHEX(LPAD(HEX(e.n),8,'0'))),t.id,e.n," +
                "CASE WHEN JSON_TYPE(t.raw)='OBJECT' THEN JSON_UNQUOTE(JSON_EXTRACT(e.raw,'$[0]')) END,0," +
                "COALESCE(CASE WHEN JSON_TYPE(t.raw)='OBJECT' THEN JSON_EXTRACT(e.raw,'$[1]') ELSE e.raw END,'null') " +
                "FROM tree t JOIN JSON_TABLE(CASE JSON_TYPE(t.raw) WHEN 'OBJECT' THEN JSON_OBJECT_TO_ARRAY(t.raw)" +
                " WHEN 'ARRAY' THEN t.raw ELSE '[]' END,'$[*]' COLUMNS(n FOR ORDINALITY,raw JSON PATH '$')) AS e)," +
                "winners AS (SELECT t.* FROM tree t WHERE t.name IS NULL OR NOT EXISTS (SELECT 1 FROM tree newer " +
                "WHERE newer.parent=t.parent AND BINARY newer.name=BINARY t.name AND newer.n>t.n))," +
                "ordered AS (SELECT w.*,ROW_NUMBER() OVER(PARTITION BY w.parent ORDER BY " +
                "CASE WHEN w.name IS NULL THEN w.n ELSE OCTET_LENGTH(w.name) END,BINARY w.name," +
                "CASE WHEN OCTET_LENGTH(w.name)>@@max_sort_length THEN (SELECT COUNT(*) FROM winners other " +
                "WHERE other.parent=w.parent AND OCTET_LENGTH(other.name)=OCTET_LENGTH(w.name) AND BINARY other.name<BINARY w.name) ELSE 0 END) AS position FROM winners w)," +
                "kept(id,location,prefix) AS (SELECT id,seed.ord,seed.txt FROM ordered" + seed + "WHERE parent IS NULL UNION ALL " +
                "SELECT c.id,CONCAT(k.location,UNHEX(LPAD(HEX(c.position),8,'0')))," +
                "CONCAT(IF(c.position=1,'',', '),IF(c.name IS NULL,'',CONCAT(" + Quote("c.name", false) + ",': '))) FROM kept k JOIN ordered c ON c.parent=k.id)," +
                "nodes AS (SELECT k.location,k.prefix,t.flag,t.raw FROM kept k JOIN tree t ON t.id=k.id),");
        }
        writer.Write("query_parts(ord,flag,part) AS (SELECT t.location,t.flag,CONCAT(t.prefix,CASE JSON_TYPE(t.raw) WHEN 'ARRAY' THEN '[' WHEN 'OBJECT' THEN '{' ELSE ");
        // SQL NULL marks a conversion failure. Count it before concatenating pieces.
        MySqlJsonScalarText.Write("t.raw", encoded, 0, writer, () => writer.Write("NULL"), () => writer.Write("NULL"), serialize: true);
        writer.Write(" END) FROM nodes t UNION ALL SELECT CONCAT(t.location,UNHEX('FFFFFFFF')),0," +
            "IF(JSON_TYPE(t.raw)='ARRAY',']','}') FROM nodes t WHERE JSON_TYPE(t.raw) IN ('ARRAY','OBJECT'))," +
            "qfold0 AS (SELECT ROW_NUMBER() OVER(ORDER BY " +
            (mysql ? "CAST(f.ord AS BINARY(404))" : MySqlBoundIndexRange.OrderBy("query_parts", false)) + ")-1 AS pos," +
            "f.part AS raw,f.flag,CHAR_LENGTH(f.part) AS chars,OCTET_LENGTH(f.part) AS bytes,f.part IS NULL AS bad FROM query_parts f)");
        // Every JSON punctuation or payload token contributes at least one
        // character. Once a group spans the declared width, any further group
        // proves overflow. Pairwise concatenation is independent of group_concat_max_len.
        // A transferable result fits in a 1 GiB MySQL/MariaDB packet.
        int levels = width is int max ? max == 1 ? 0 : System.Numerics.BitOperations.Log2((uint)(max - 1)) + 1 : 30;
        string fits = limit is null ? "" : " AND SUM(chars)<=" + limit;
        for (int level = 1; level <= levels; level++)
        {
            string previous = (level - 1).ToString(CultureInfo.InvariantCulture);
            string next = level.ToString(CultureInfo.InvariantCulture);
            writer.Write(",qfold" + next + " AS (SELECT pos DIV 2 AS pos,CASE WHEN COUNT(raw)=COUNT(*)" + fits + " AND SUM(bytes)<=@@max_allowed_packet THEN CONCAT_WS('',MAX(CASE WHEN MOD(pos,2)=0 THEN raw END)," +
                "MAX(CASE WHEN MOD(pos,2)=1 THEN raw END)) END AS raw,MIN(flag) AS flag,SUM(chars) AS chars,SUM(bytes) AS bytes," +
                "MAX(bad) AS bad FROM qfold" + previous + " GROUP BY pos DIV 2)");
        }
        writer.Write(",totals AS (SELECT MIN(flag) AS flag,MAX(bad) AS bad,SUM(chars) AS chars,SUM(bytes) AS bytes,MAX(raw) AS raw " +
            "FROM qfold" + levels.ToString(CultureInfo.InvariantCulture) + ")");
    }

    internal static void Write(JsonConstructionNode node, int? width, bool encoded, ISqlWriter writer)
    {
        WriteRows(width, encoded, writer);
        string tooLong = width is int max ? " OR chars>" + max.ToString(CultureInfo.InvariantCulture) : "";
        writer.Write(" SELECT CASE WHEN flag IS NULL OR flag=-3 THEN NULL WHEN flag=-1 THEN ");
        Outcome(node.OnEmpty);
        writer.Write(" WHEN flag=-2 OR bad" + tooLong + " THEN ");
        Outcome(node.OnError);
        writer.Write(" WHEN bytes>@@max_allowed_packet THEN ");
        Error();
        writer.Write(" ELSE raw END FROM totals)");

        void Error() => writer.Write("(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS failed WHERE totals.flag IS NOT NULL)");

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
