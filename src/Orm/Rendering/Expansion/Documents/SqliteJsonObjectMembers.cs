namespace Korda.Orm;

internal static class SqliteJsonObjectMembers
{
    // JSON1's scalar value column converts numbers to SQLite INTEGER or REAL. Split
    // only top-level separators in valid, compact JSON so every value keeps its lexeme.
    // Use byte offsets and the database encoding's ASCII code-unit width to avoid
    // repeatedly counting all preceding Unicode characters for substr().
    // SQL/JSON uses the last value of a duplicate key. The reference JSONB path
    // visits object keys by UTF-8 byte length and then by their bytes.
    // A UTF-16 database stores text-to-BLOB casts in its own byte order. Compute
    // equivalent UTF-8 lengths and code-point sort keys in that case, including
    // embedded NULs and supplementary characters. unicode() reports NULL for NUL,
    // which advances one code unit and formats as 000000. UTF-8 uses the original bytes.
    private static string ReadMembers(string item) => $$"""
        WITH RECURSIVE object_input(doc,unit) AS MATERIALIZED (SELECT CAST(json({{item}}) AS BLOB),length(CAST('a' AS BLOB))),
        scan(pos,depth,quoted,escaped) AS (
          SELECT 1+unit,1,0,0 FROM object_input UNION ALL
          SELECT pos+unit, depth+CASE WHEN quoted THEN 0 WHEN substr(doc,pos,unit) IN (CAST('{' AS BLOB),CAST('[' AS BLOB)) THEN 1
            WHEN substr(doc,pos,unit) IN (CAST('}' AS BLOB),CAST(']' AS BLOB)) THEN -1 ELSE 0 END,
            CASE WHEN NOT escaped AND substr(doc,pos,unit)=CAST('"' AS BLOB) THEN NOT quoted ELSE quoted END,
            quoted AND NOT escaped AND substr(doc,pos,unit)=CAST(char(92) AS BLOB)
          FROM scan,object_input WHERE depth>0
        ), delimiter(pos,op) AS (
          SELECT pos,CAST(substr(doc,pos,unit) AS TEXT) FROM scan,object_input
          WHERE depth=1 AND NOT quoted AND substr(doc,pos,unit) IN (CAST(':' AS BLOB),CAST(',' AS BLOB),CAST('}' AS BLOB))
        ), span(pos,op,before,after) AS (
          SELECT pos,op,lag(pos,1,1) OVER(ORDER BY pos),lead(pos) OVER(ORDER BY pos) FROM delimiter
        ), member(pos,label,raw) AS (
          SELECT pos,json_extract(CAST(substr(doc,before+unit,pos-before-unit) AS TEXT),'$'),
            CAST(substr(doc,pos+unit,after-pos-unit) AS TEXT)
          FROM span,object_input WHERE op=':'
        )
        """;

    internal static string Lookup(string item, string key) =>
        "(" + ReadMembers(item) + " SELECT raw FROM member WHERE label = " + key + " COLLATE BINARY ORDER BY pos DESC LIMIT 1)";

    internal static string Values(string item, bool includeKeys = false) => "(" + ReadMembers(item) + $$"""
        , latest(label,raw,choice) AS (
          SELECT label,raw,row_number() OVER(PARTITION BY label ORDER BY pos DESC) FROM member
        ), wide(label,raw,bytes,pos,cp,sort,width) AS (
          SELECT label,raw,CAST(label AS BLOB),1,unicode(label),'',0 FROM latest,object_input WHERE choice=1 AND unit=2
          UNION ALL
          SELECT label,raw,bytes,pos+CASE WHEN cp>=65536 THEN 4 ELSE 2 END,
            unicode(CAST(substr(bytes,pos+CASE WHEN cp>=65536 THEN 4 ELSE 2 END) AS TEXT)),
            sort||printf('%06x',cp),width+CASE WHEN cp>=65536 THEN 4 WHEN cp>=2048 THEN 3 WHEN cp>=128 THEN 2 ELSE 1 END
          FROM wide WHERE pos<=length(bytes)
        ), ranked(label,raw,width,sort) AS (
          SELECT label,raw,length(CAST(label AS BLOB)),hex(CAST(label AS BLOB)) FROM latest,object_input WHERE choice=1 AND unit=1
          UNION ALL SELECT label,raw,width,sort FROM wide WHERE pos>length(bytes)
        )
        SELECT json_group_array({{(includeKeys ? "json_array(label,raw)" : "raw")}} ORDER BY width,sort) FROM ranked)
        """;
}
