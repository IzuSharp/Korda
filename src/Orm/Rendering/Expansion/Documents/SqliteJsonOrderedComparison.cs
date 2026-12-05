namespace Korda.Orm;

internal static class SqliteJsonOrderedComparison
{
    // Numeric ordering compares sign, decimal point position and significant digits.
    // UTF-16 files need an explicit code-point key for string ordering. SQLite's
    // binary collation follows the database byte representation.
    internal static string State(string item, bool strict, bool numericOnly, bool member = false)
    {
        string arguments = Operands(item, strict, member, out string members);
        string literalKinds = member ? """
            WHEN kind IS NULL THEN 1
            WHEN kind='null' OR substr(s.p,2)='null' OR kind IN ('true','false') AND substr(s.p,2) IN ('true','false')
              THEN 2*CASE WHEN kind=substr(s.p,2) THEN substr(s.p,1,1)='=' ELSE substr(s.p,1,1)='!' END
            """ : "WHEN kind='null' THEN CASE WHEN substr(s.p,1,1)='!' THEN 2 ELSE 0 END";
        string keys = numericOnly ? "keys(i,category,sign,k) AS (SELECT i,'n',sign,k FROM numkey)" : """
             encoding(unit) AS (
               SELECT length(CAST('a' AS BLOB))
             ), word(i,bytes) AS MATERIALIZED (
               SELECT i,CAST((j ->> '$') AS BLOB) FROM kind WHERE t='text'
             ), wide(i,bytes,pos,cp,k) AS (
               SELECT i,bytes,1,coalesce(unicode(CAST(bytes AS TEXT)),0),'' FROM word,encoding WHERE unit=2
               UNION ALL
               SELECT i,bytes,pos+CASE WHEN cp<65536 THEN 2 ELSE 4 END,
                 coalesce(unicode(CAST(substr(bytes,pos+CASE WHEN cp<65536 THEN 2 ELSE 4 END) AS TEXT)),0),
                 k||printf('%06x',cp) FROM wide WHERE pos<=length(bytes)
             ), keys(i,category,sign,k) AS (
               SELECT i,'n',sign,k FROM numkey
               UNION ALL SELECT i,'s',1,hex(bytes) FROM word,encoding WHERE unit=1
               UNION ALL SELECT i,'s',1,k FROM wide WHERE pos>length(bytes)
             )
             """;
        return $$"""
            (WITH RECURSIVE {{members}}args(i,j) AS MATERIALIZED (
               SELECT -1,substr(s.p,2) UNION ALL {{arguments}}
             ), kind(i,j,t) AS MATERIALIZED (
               SELECT i,j,json_type(j) FROM args
             ), number(i,mantissa,exponent) AS (
               SELECT i,CASE WHEN mark=0 THEN j ELSE substr(j,1,mark-1) END,
                 CASE WHEN mark=0 THEN 0 ELSE CAST(substr(j,mark+1) AS INTEGER) END
               FROM (SELECT i,j,instr(lower(j),'e') AS mark FROM kind WHERE t IN ('integer','real'))
             ), digits(i,negative,coefficient,exponent,fraction) AS (
               SELECT i,substr(mantissa,1,1)='-',ltrim(replace(ltrim(mantissa,'-'),'.',''),'0'),exponent,
                 CASE WHEN instr(mantissa,'.')=0 THEN 0 ELSE length(mantissa)-instr(mantissa,'.') END
               FROM number
             ), numkey(i,sign,k) AS (
               SELECT i,CASE WHEN coefficient='' THEN 0 WHEN negative THEN -1 ELSE 1 END,
                 CASE WHEN coefficient='' THEN '' ELSE
                   printf('%06d',length(coefficient)+exponent-fraction+16384)||rtrim(coefficient,'0') END
               FROM digits WHERE exponent BETWEEN fraction-16383 AND 1073741823
                 AND (coefficient='' OR length(coefficient)+exponent-fraction<=131072)
             ), {{keys}}, pair(kind,cmp) AS (
               SELECT a.t,CASE WHEN l.category=r.category THEN
                 CASE WHEN l.sign<r.sign THEN -1 WHEN l.sign>r.sign THEN 1 WHEN l.k=r.k THEN 0
                   WHEN l.k<r.k THEN -l.sign ELSE l.sign END END
               FROM kind a LEFT JOIN keys l ON l.i=a.i LEFT JOIN keys r ON r.i=-1 WHERE a.i>=0
             )
             SELECT coalesce(max(CASE
               {{literalKinds}}
               WHEN cmp IS NULL THEN 1
               ELSE 2*CASE substr(s.p,1,1) WHEN '=' THEN cmp=0 WHEN '!' THEN cmp<>0
                 WHEN '<' THEN cmp<0 WHEN 'L' THEN cmp<=0 WHEN '>' THEN cmp>0 ELSE cmp>=0 END END),0)
             FROM pair)
            """;
    }

    internal static string Operands(string item, bool strict, bool member, out string members)
    {
        members = "filter_input(j) AS MATERIALIZED (SELECT " + item + "),";
        string arguments = strict ? "SELECT 0,j FROM filter_input" : """
            SELECT c.key,CASE WHEN json_type(j)='array' THEN j -> CAST(c.key AS INTEGER) ELSE j END
            FROM filter_input JOIN json_each(CASE WHEN json_type(j)='array' THEN j ELSE '[0]' END) c
            """;
        if (member)
        {
            // Lax member access unwraps a parent array, then comparison unwraps its
            // projected values. A missing strict member is unknown. A missing lax
            // member contributes no pair. Keep the last member for duplicate names.
            members += $$"""
                objects(idx,obj) AS (
                  {{arguments}} UNION ALL SELECT idx,json_remove(obj,s.member_path) FROM objects
                  WHERE json_remove(obj,s.member_path) -> s.member_path IS NOT NULL
                ), projected(j) AS MATERIALIZED (
                  SELECT obj -> s.member_path FROM objects
                  WHERE obj -> s.member_path IS NULL OR json_remove(obj,s.member_path) -> s.member_path IS NULL
                ),
                """;
            arguments = strict ? "SELECT row_number() OVER(), j FROM projected" : """
                SELECT row_number() OVER(),CASE WHEN json_type(j)='array' THEN j -> CAST(c.key AS INTEGER) ELSE j END
                FROM projected JOIN json_each(CASE WHEN json_type(j)='array' THEN j ELSE '[0]' END) c
                WHERE j IS NOT NULL
                """;
        }
        return arguments;
    }

}
