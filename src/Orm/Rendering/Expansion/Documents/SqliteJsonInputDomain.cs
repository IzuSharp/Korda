namespace Korda.Orm;

internal static class SqliteJsonInputDomain
{
    // SQL/JSON converts the input document before selecting items or applying
    // ON ERROR. Check the original numeric lexemes, including duplicate and
    // unselected members. JSON1's numeric atoms have already lost precision.
    internal static void WriteFailureCases(ISqlWriter writer)
    {
        writer.Write("""
            WHEN instr(d,char(92)||'u0000')>0 AND EXISTS(
              SELECT 1 FROM json_tree(d) WHERE instr(key,char(0))>0 OR type='text' AND instr(atom,char(0))>0
            ) THEN json_extract('invalid JSON Unicode input','$')
            """);
        // A short document with only small exponents cannot exceed PostgreSQL
        // NUMERIC's 131072 whole digits or 16383 fractional digits.
        writer.Write($$"""
             WHEN (length(CAST(d AS BLOB))>=16000 OR d GLOB '*[0-9][eE][+0-9-][0-9][0-9]*')
               AND EXISTS(SELECT 1 FROM json_tree(d) WHERE typeof(atom)='real') AND EXISTS(
              WITH RECURSIVE input_bytes(doc,unit) AS MATERIALIZED (SELECT CAST(d AS BLOB),length(CAST('a' AS BLOB))),
              scan(pos,ch,quoted,escaped,first) AS (
                SELECT 1,CAST(substr(doc,1,unit) AS TEXT),0,0,0 FROM input_bytes
                UNION ALL SELECT pos+unit,CAST(substr(doc,pos+unit,unit) AS TEXT),
                  CASE WHEN ch='"' AND NOT escaped THEN NOT quoted ELSE quoted END,
                  quoted AND NOT escaped AND ch=char(92),
                  CASE WHEN quoted THEN 0 WHEN first>0 AND ch IN ('0','1','2','3','4','5','6','7','8','9','-','+','.','e','E')
                    THEN first WHEN ch BETWEEN '0' AND '9' OR ch='-' THEN pos ELSE 0 END
                FROM scan CROSS JOIN input_bytes WHERE pos<=length(doc)
              ), tokens(j) AS (
                SELECT CAST(substr(doc,first,pos-first) AS TEXT) FROM scan CROSS JOIN input_bytes
                WHERE first>0 AND ch IN ('',',','}',']',' ',char(9),char(10),char(13))
              ), {{SqliteJsonIntegerWriter.DecimalInput("tokens")}}
              SELECT 1 FROM decimal_parts WHERE exponent NOT BETWEEN fraction-16383 AND 1073741823
                OR coefficient<>'' AND length(coefficient)+exponent-fraction>131072
            ) THEN abs(-9223372036854775808)
            """);
        writer.Write(" ");
    }
}
