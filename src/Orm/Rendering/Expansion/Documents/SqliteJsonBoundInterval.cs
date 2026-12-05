namespace Korda.Orm;

internal static class SqliteJsonBoundInterval
{
    // Bind admits the same selected token and precision as the literal classifier.
    // Keep signed arithmetic throughout so a representable negative endpoint never
    // requires an intermediate positive magnitude larger than SQLite's INTEGER.
    internal static void Write(bool query, int precision, ISqlWriter writer)
    {
        int scale = 1;
        for (int i = precision; i < 6; i++) scale *= 10;
        string unwrap = query
            ? " UNION ALL SELECT item -> 0 FROM tokens WHERE json_type(item)='array' AND json_array_length(item)=1"
            : "";
        string last = query ? " WHERE json_type(item)<>'array' OR json_array_length(item)<>1" : "";
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL ELSE (WITH RECURSIVE
              tokens(item) AS (SELECT j{{unwrap}}),
              selected(kind,token) AS MATERIALIZED (
                SELECT json_type(item), CASE WHEN json_type(item)='text' THEN item ->> '$' ELSE item END FROM tokens{{last}}
              ),
              words(kind,t,split) AS MATERIALIZED (SELECT kind,token,instr(token,' ') FROM selected),
              parts(kind,days,tail,has_days) AS MATERIALIZED (
                SELECT kind,CASE WHEN split>0 THEN CAST(substr(t,1,split-1) AS INTEGER) ELSE 0 END,substr(t,split+1),split>0 FROM words
              ),
              clock(kind,days,t) AS MATERIALIZED (
                SELECT kind,days,CASE WHEN NOT has_days THEN tail WHEN instr(tail,' ')=0 THEN '0'
                                      ELSE substr(tail,instr(tail,' ')+1) END FROM parts
              ),
              magnitude(kind,days,sign,t) AS MATERIALIZED (
                SELECT kind,days,CASE WHEN substr(t,1,1)='-' THEN -1 ELSE 1 END,ltrim(t,'+-') FROM clock
              ),
              whole(kind,days,sign,t,frac) AS MATERIALIZED (
                SELECT kind,days,sign,CASE WHEN instr(t,'.')>0 THEN substr(t,1,instr(t,'.')-1) ELSE t END,
                       CASE WHEN instr(t,'.')>0 THEN CAST(substr(substr(t,instr(t,'.')+1)||'000000',1,6) AS INTEGER) ELSE 0 END
                FROM magnitude
              ),
              seconds(kind,days,sign,sec,frac) AS MATERIALIZED (
                SELECT kind,days,sign,CASE WHEN instr(t,':')=0 THEN CAST(t AS INTEGER)
                   ELSE CAST(substr(t,1,instr(t,':')-1) AS INTEGER)*3600 +
                        CAST(substr(t,instr(t,':')+1,2) AS INTEGER)*60 + CAST(substr(t,-2) AS INTEGER) END,frac FROM whole
              ),
              micros(kind,days,n) AS MATERIALIZED (SELECT kind,days,sign*sec*1000000+sign*frac FROM seconds)
              SELECT CASE kind WHEN 'null' THEN {{(query ? 1 : 0)}} WHEN 'true' THEN 1 WHEN 'false' THEN 1
                         WHEN 'object' THEN 1 WHEN 'array' THEN 1
                         ELSE CAST(days*86400000000 + ((n + CASE WHEN n<0 THEN -{{scale/2}} ELSE {{scale/2}} END)
                                                  /{{scale}})*{{scale}} AS TEXT) END FROM micros) END
            """);
    }
}
