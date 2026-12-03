namespace Korda.Orm;

// JSON_QUERY RETURNING text serializes the selected SQL/JSON item, including
// JSONB member ordering and decimal scale. Read number lexemes before JSON1 can
// coerce them to INTEGER or REAL. Closing tokens sort after their entire subtree.
internal static class SqliteJsonQueryText
{
    internal const string SelectText = "SELECT CASE WHEN count(part)<count(*) THEN 1 ELSE group_concat(part,'' ORDER BY location COLLATE BINARY) END FROM tokens";

    internal static void Write(string result, ISqlWriter writer)
    {
        writer.Write("(WITH RECURSIVE ");
        WriteTree(result, writer);
        writer.Write(SelectText + ")");
    }

    internal static void WriteTree(string result, ISqlWriter writer) => writer.Write($$"""
        tree(location,raw,prefix) AS (
          SELECT '',{{result}},'' WHERE ({{result}}) IS NOT NULL
          UNION ALL
          SELECT t.location||printf('/%010d',e.key),
            CASE json_type(t.raw) WHEN 'object' THEN e.value ->> '$[1]'
              ELSE t.raw -> ('$['||e.key||']') END,
            CASE WHEN e.key=0 THEN '' ELSE ', ' END ||
            CASE json_type(t.raw) WHEN 'object' THEN json_quote(e.value ->> '$[0]')||': ' ELSE '' END
          FROM tree t JOIN json_each(CASE json_type(t.raw)
            WHEN 'object' THEN {{SqliteJsonObjectMembers.Values("t.raw", includeKeys: true)}}
            WHEN 'array' THEN t.raw ELSE '[]' END) e
        ), tokens(location,part) AS (
          SELECT location,prefix||CASE json_type(raw)
            WHEN 'array' THEN '[' WHEN 'object' THEN '{' WHEN 'text' THEN json_quote(raw ->> '$')
            WHEN 'true' THEN 'true' WHEN 'false' THEN 'false' WHEN 'null' THEN 'null'
            ELSE (WITH item_input(j) AS (SELECT raw), {{SqliteJsonNumericStep.SplitDecimal}}
              SELECT CASE WHEN negative AND (whole<>'0' OR rtrim(tail,'0')<>'') THEN '-' ELSE '' END
                ||whole||CASE WHEN tail='' THEN '' ELSE '.'||tail END FROM split) END
          FROM tree
          UNION ALL SELECT location||'~',CASE json_type(raw) WHEN 'array' THEN ']' ELSE '}' END
          FROM tree WHERE json_type(raw) IN ('array','object')
        )
        """);
}
