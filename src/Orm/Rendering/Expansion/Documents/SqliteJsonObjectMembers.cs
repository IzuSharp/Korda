namespace Korda.Orm;

internal static class SqliteJsonObjectMembers
{
    // JSON1's scalar value column converts numbers to SQLite INTEGER or REAL. Split
    // only top-level separators in valid, compact JSON so every value keeps its lexeme.
    // SQL/JSON uses the last value of a duplicate key. The reference JSONB path
    // visits object keys by UTF-8 byte length and then by their bytes.
    // A UTF-16 database stores text-to-BLOB casts in its own byte order. Compute
    // equivalent UTF-8 lengths and code-point sort keys in that case, including
    // embedded NULs and supplementary characters. UTF-8 uses the original bytes.
    internal static string Values(string item) => $$"""
        (WITH RECURSIVE object_input(doc) AS (SELECT json({{item}})),
        scan(pos,depth,quoted,escaped) AS (
          SELECT 2,1,0,0 UNION ALL
          SELECT pos+1, depth+CASE WHEN quoted THEN 0 WHEN substr(doc,pos,1) IN ('{','[') THEN 1
            WHEN substr(doc,pos,1) IN ('}',']') THEN -1 ELSE 0 END,
            CASE WHEN NOT escaped AND substr(doc,pos,1)='"' THEN NOT quoted ELSE quoted END,
            quoted AND NOT escaped AND substr(doc,pos,1)=char(92)
          FROM scan,object_input WHERE depth>0
        ), delimiter(pos,op) AS (
          SELECT pos,substr(doc,pos,1) FROM scan,object_input
          WHERE depth=1 AND NOT quoted AND substr(doc,pos,1) IN (':',',','}')
        ), span(pos,op,before,after) AS (
          SELECT pos,op,lag(pos,1,1) OVER(ORDER BY pos),lead(pos) OVER(ORDER BY pos) FROM delimiter
        ), member(pos,label,raw) AS (
          SELECT pos,json_extract(substr(doc,before+1,pos-before-1),'$'),substr(doc,pos+1,after-pos-1)
          FROM span,object_input WHERE op=':'
        ), latest(label,raw,choice) AS (
          SELECT label,raw,row_number() OVER(PARTITION BY label ORDER BY pos DESC) FROM member
        ), encoding(unit) AS (SELECT length(CAST('a' AS BLOB))),
        wide(raw,bytes,pos,cp,sort,width) AS (
          SELECT raw,CAST(label AS BLOB),1,coalesce(unicode(label),0),'',0 FROM latest,encoding WHERE choice=1 AND unit=2
          UNION ALL
          SELECT raw,bytes,pos+CASE WHEN cp<65536 THEN 2 ELSE 4 END,
            coalesce(unicode(CAST(substr(bytes,pos+CASE WHEN cp<65536 THEN 2 ELSE 4 END) AS TEXT)),0),
            sort||printf('%06x',cp),width+CASE WHEN cp<128 THEN 1 WHEN cp<2048 THEN 2 WHEN cp<65536 THEN 3 ELSE 4 END
          FROM wide WHERE pos<=length(bytes)
        ), ranked(raw,width,sort) AS (
          SELECT raw,length(CAST(label AS BLOB)),hex(CAST(label AS BLOB)) FROM latest,encoding WHERE choice=1 AND unit=1
          UNION ALL SELECT raw,width,sort FROM wide WHERE pos>length(bytes)
        )
        SELECT json_group_array(raw ORDER BY width,sort) FROM ranked)
        """;
}
