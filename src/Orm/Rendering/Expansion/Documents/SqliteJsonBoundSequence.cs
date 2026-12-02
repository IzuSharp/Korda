namespace Korda.Orm;

internal static class SqliteJsonBoundSequence
{
    // A parameter is validated at Bind. A column can change on every row, so its
    // grammar and index bounds are checked on that row before evaluating the path.
    internal static void Write(bool wrapMultiple, bool columnPath, ISqlWriter writer)
    {
        const string tokenLength = "CASE WHEN substr(tail,1,1)='[' THEN instr(tail,']') " +
            "ELSE instr(replace(substr(tail,2)||'.','[','.'),'.') END";
        const string unwrap = "s.kind='.' AND NOT c.strict_mode AND json_type(w.item)='array'";
        const string candidate = "CASE WHEN " + unwrap + " THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END";
        string member = SqliteJsonObjectMembers.Lookup(candidate, "s.arg");
        const string whitespace = "char(9,10,13,32)";
        string validation = columnPath ? $$"""
            , validity(ok) AS MATERIALIZED (
               SELECT typeof(bound_path)='text' AND instr(bound_path,char(0))=0 AND
                 (substr(path,1,1)='$' OR (instr(path,'$')>1 AND
                   lower(rtrim(substr(path,1,instr(path,'$')-1),{{whitespace}})) IN ('strict','lax'))) AND
                 NOT EXISTS(SELECT 1 FROM steps WHERE NOT (
                   kind='.' AND arg GLOB '[A-Za-z_]*' AND arg NOT GLOB '*[^A-Za-z_0-9]*' OR
                   kind='[' AND arg<>'' AND arg NOT GLOB '*[^0-9]*' AND (arg='0' OR substr(arg,1,1)<>'0')
                     AND length(arg)<=10 AND CAST(arg AS INTEGER)<=2147483647
                 )) AND EXISTS(SELECT 1 FROM tokens WHERE tail='') FROM input
             )
            """ : "";
        writer.Write($$"""
            WITH RECURSIVE input(path) AS MATERIALIZED (SELECT trim(bound_path,char(9,10,13,32))),
            config(tail,strict_mode) AS MATERIALIZED (
              SELECT substr(path,instr(path,'$')+1),lower(substr(path,1,6))='strict' FROM input
            ), tokens(i,tail) AS (
              SELECT 0,tail FROM config UNION ALL
              SELECT i+1,substr(tail,({{tokenLength}})+1) FROM tokens WHERE tail<>''{{(columnPath ? " AND (" + tokenLength + ")>0" : "")}}
            ), steps(i,kind,arg) AS MATERIALIZED (
              SELECT i,substr(tail,1,1),substr(tail,2,({{tokenLength}})-CASE substr(tail,1,1) WHEN '[' THEN 2 ELSE 1 END)
              FROM tokens WHERE tail<>''
            ){{validation}}, walk(i,item,ord) AS (
              SELECT 0,d,''{{(columnPath ? " WHERE (SELECT ok FROM validity) AND typeof(d)='text' AND instr(d,char(0))=0 AND json_valid(d)" : "")}} UNION ALL
              SELECT w.i+1,
                CASE WHEN s.kind='.' THEN CASE WHEN json_type({{candidate}})='object' THEN {{member}} END
                  WHEN json_type(w.item)='array' THEN w.item -> CAST(s.arg AS INTEGER)
                  WHEN NOT c.strict_mode AND s.arg='0' THEN w.item END,
                w.ord||printf('%010d',a.key)
              FROM walk w JOIN steps s ON s.i=w.i CROSS JOIN config c
              JOIN json_each(CASE WHEN {{unwrap}} THEN w.item ELSE '[0]' END) a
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
