namespace Korda.Orm;

internal static class SqliteJsonBoundSequence
{
    // Bind validates the member/index grammar. Tokenize its original text inside
    // the fixed SQL. A changed parameter may have a different depth or mode.
    internal static void Write(bool wrapMultiple, ISqlWriter writer)
    {
        const string tokenLength = "CASE WHEN substr(tail,1,1)='[' THEN instr(tail,']') " +
            "ELSE instr(replace(substr(tail,2)||'.','[','.'),'.') END";
        const string unwrap = "s.kind='.' AND NOT c.strict_mode AND json_type(w.item)='array'";
        const string candidate = "CASE WHEN " + unwrap + " THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END";
        string member = SqliteJsonObjectMembers.Lookup(candidate, "s.arg");
        writer.Write($$"""
            WITH RECURSIVE input(path) AS MATERIALIZED (SELECT trim(bound_path,char(9,10,13,32))),
            config(tail,strict_mode) AS MATERIALIZED (
              SELECT substr(path,instr(path,'$')+1),lower(substr(path,1,6))='strict' FROM input
            ), tokens(i,tail) AS (
              SELECT 0,tail FROM config UNION ALL
              SELECT i+1,substr(tail,({{tokenLength}})+1) FROM tokens WHERE tail<>''
            ), steps(i,kind,arg) AS MATERIALIZED (
              SELECT i,substr(tail,1,1),substr(tail,2,({{tokenLength}})-CASE substr(tail,1,1) WHEN '[' THEN 2 ELSE 1 END)
              FROM tokens WHERE tail<>''
            ), walk(i,item,ord) AS (
              SELECT 0,d,'' UNION ALL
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
        writer.Write("END AS many,max(item IS NULL AND (SELECT strict_mode FROM config)) AS failed " +
            "FROM walk WHERE item IS NULL OR i=(SELECT count(*) FROM steps)");
    }
}
