namespace Korda.Orm;

internal static class SqliteJsonBoundSequence
{
    // A parameter is validated at Bind. A column can change on every row, so its
    // grammar and index bounds are checked on that row before evaluating the path.
    internal static void Write(bool wrapMultiple, bool columnPath, ISqlWriter writer, bool arrayWildcard = false)
    {
        const string identifier = "arg GLOB ('[A-Za-z_'||char(128)||'-'||char(1114111)||']*') AND " +
            "arg NOT GLOB ('*[^A-Za-z_0-9'||char(128)||'-'||char(1114111)||']*')";
        const string unwrap = "s.kind='.' AND NOT c.strict_mode AND json_type(w.item)='array'";
        const string candidate = "CASE WHEN " + unwrap + " THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END";
        string member = SqliteJsonObjectMembers.Lookup(candidate,
            """CASE WHEN substr(s.arg,1,1)='"' THEN json_extract(s.arg,'$') ELSE s.arg END""");
        const string whitespace = "char(9,10,13,32)";
        string wildcard = "s.kind='[' AND trim(s.arg," + whitespace + ")='*'";
        string wildcardStep = arrayWildcard ? " OR kind='[' AND trim(arg," + whitespace + ")='*'" : string.Empty;
        string iterate = arrayWildcard ? "(" + unwrap + " OR (" + wildcard + " AND json_type(w.item)='array'))" : unwrap;
        string wildcardValue = arrayWildcard
            ? "\n                  WHEN " + wildcard + " THEN CASE WHEN json_type(w.item)='array' THEN w.item -> CAST(a.key AS INTEGER) WHEN NOT c.strict_mode THEN w.item END"
            : string.Empty;
        // JSON1 accepts isolated escaped UTF-16 surrogates, SQL/JSON path names
        // require Unicode scalar values. Inspect actual escapes only; the same
        // text after an escaped backslash is an ordinary part of the member name.
        string validation = columnPath ? $$"""
            , surrogate(pos,kind) AS MATERIALIZED (
                SELECT pos,lower(substr(tail,pos+3,1)) FROM scan,config
                WHERE quoted AND NOT escaped AND substr(tail,pos,2)=char(92)||'u'
                  AND lower(substr(tail,pos+2,1))='d' AND lower(substr(tail,pos+3,1)) IN ('8','9','a','b','c','d','e','f')
              ), validity(ok) AS MATERIALIZED (
               SELECT typeof(bound_path)='text' AND instr(bound_path,char(0))=0 AND
                 (substr(path,1,1)='$' OR (instr(path,'$')>1 AND
                   lower(rtrim(substr(path,1,instr(path,'$')-1),{{whitespace}})) IN ('strict','lax'))) AND
                 NOT EXISTS(SELECT 1 FROM surrogate s WHERE CASE WHEN s.kind IN ('8','9','a','b')
                   THEN NOT EXISTS(SELECT 1 FROM surrogate n WHERE n.pos=s.pos+6 AND n.kind IN ('c','d','e','f'))
                   ELSE NOT EXISTS(SELECT 1 FROM surrogate n WHERE n.pos=s.pos-6 AND n.kind IN ('8','9','a','b')) END) AND
                 NOT EXISTS(SELECT 1 FROM steps WHERE NOT (
                   kind='.' AND ({{identifier}} OR substr(arg,1,1)='"' AND json_valid(arg)) OR
                   kind='[' AND arg<>'' AND arg NOT GLOB '*[^0-9]*' AND (arg='0' OR substr(arg,1,1)<>'0')
                     AND length(arg)<=10 AND CAST(arg AS INTEGER)<=2147483647{{wildcardStep}}
                 )) AND EXISTS(SELECT 1 FROM tokens,config WHERE pos=length(tail)+1) FROM input
             )
            """ : "";
        writer.Write($$"""
            WITH RECURSIVE input(path) AS MATERIALIZED (SELECT trim(bound_path,char(9,10,13,32))),
            config(tail,strict_mode) AS MATERIALIZED (
              SELECT substr(path,instr(path,'$')+1),lower(substr(path,1,6))='strict' FROM input
            ), scan(pos,quoted,escaped) AS (
              SELECT 1,0,0 UNION ALL SELECT pos+1,
                CASE WHEN NOT escaped AND substr(tail,pos,1)='"' THEN NOT quoted ELSE quoted END,
                quoted AND NOT escaped AND substr(tail,pos,1)=char(92)
              FROM scan,config WHERE pos<=length(tail)
            ), quotes(pos,is_end,next_quote) AS MATERIALIZED (
              SELECT pos,quoted,lead(pos) OVER (ORDER BY pos) FROM scan,config
              WHERE NOT escaped AND substr(tail,pos,1)='"'
            ), parts(pos,kind,size) AS MATERIALIZED (
              SELECT s.pos,substr(tail,s.pos,1),CASE WHEN substr(tail,s.pos,1)='[' THEN instr(substr(tail,s.pos),']')
                WHEN substr(tail,s.pos,2)='."' THEN coalesce(q.next_quote-s.pos+1,0)
                ELSE instr(replace(substr(tail,s.pos+1)||'.','[','.'),'.') END
              FROM scan s CROSS JOIN config LEFT JOIN quotes q ON q.pos=s.pos+1 AND NOT q.is_end
              WHERE NOT s.quoted AND substr(tail,s.pos,1) IN ('.','[')
            ), tokens(i,pos) AS (
              SELECT 0,1 UNION ALL SELECT i+1,t.pos+p.size FROM tokens t JOIN parts p ON p.pos=t.pos WHERE p.size>0
            ), steps(i,kind,arg) AS MATERIALIZED (
              SELECT i,kind,substr(tail,t.pos+1,size-CASE kind WHEN '[' THEN 2 ELSE 1 END)
              FROM tokens t JOIN parts p ON p.pos=t.pos CROSS JOIN config
            ){{validation}}, walk(i,item,ord) AS (
              SELECT 0,d,''{{(columnPath ? " WHERE (SELECT ok FROM validity) AND typeof(d)='text' AND instr(d,char(0))=0 AND json_valid(d)" : "")}} UNION ALL
              SELECT w.i+1,
                CASE WHEN s.kind='.' THEN CASE WHEN json_type({{candidate}})='object' THEN {{member}} END{{wildcardValue}}
                  WHEN json_type(w.item)='array' THEN w.item -> CAST(s.arg AS INTEGER)
                  WHEN NOT c.strict_mode AND s.arg='0' THEN w.item END,
                w.ord||printf('%010d',a.key)
              FROM walk w JOIN steps s ON s.i=w.i CROSS JOIN config c
              JOIN json_each(CASE WHEN {{iterate}} THEN w.item ELSE '[0]' END) a
              WHERE w.item IS NOT NULL
            )
            SELECT min(item) AS j, CASE WHEN count(item)>1 THEN
            """);
        writer.Write(wrapMultiple ? " '[' || group_concat(item, ',' ORDER BY ord) || ']' " : " 1 ");
        string failed = "max(item IS NULL AND (SELECT strict_mode FROM config))";
        if (columnPath) failed = "CASE WHEN NOT (SELECT ok FROM validity) THEN 2 ELSE " + failed + " END";
        writer.Write("END AS many," + failed + " AS failed " +
            "FROM walk WHERE item IS NULL OR i=(SELECT count(*) FROM steps)");
    }
}
