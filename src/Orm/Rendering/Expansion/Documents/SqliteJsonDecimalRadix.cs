namespace Korda.Orm;

internal static class SqliteJsonDecimalRadix
{
    // NUMERIC has up to 131072 integer digits. The length and leading 14
    // digits of 10^131072 reject obvious overflow before conversion. Equal
    // prefixes still require the complete decimal length check in SplitDecimal.
    // The short path already handles the first 94 binary, 32 octal or 24 hex digits.
    // Scan equivalent groups of 20 bits (or 21 for octal) from the left.
    // For each group compute previous * multiplier + group, carrying from the
    // low end of 12-digit decimal limbs. Every product fits SQLite INTEGER.
    internal const string Wide = """
        radix_limits(radix,max_digits,leading,stride,multiplier) AS (VALUES
          (2,435412,'11011000101001',20,1048576),(8,145138,'15424745005776',7,2097152),
          (16,108853,'d8a7940bfe7769',5,1048576)
        ), wide_word(negative,radix,digits,stride,multiplier) AS MATERIALIZED (
          SELECT negative,radix,CAST(digits AS BLOB),stride,multiplier FROM radix_digits JOIN radix_limits USING(radix)
          WHERE length(digits)>CASE radix WHEN 2 THEN 94 WHEN 8 THEN 32 ELSE 24 END AND
            (length(digits)<max_digits OR length(digits)=max_digits AND substr(digits,1,14) COLLATE BINARY<=leading)
        ), radix_chunks(chunk,pos,unit) AS (
          SELECT 0,1,0 FROM wide_word UNION ALL
          SELECT chunk+CASE WHEN pos%stride=length(digits)%stride THEN 1 ELSE 0 END,pos+1,
            (CASE WHEN pos>1 AND (pos-1)%stride=length(digits)%stride THEN 0 ELSE unit END)*radix
              +instr('0123456789abcdef',CAST(substr(digits,pos,1) AS TEXT))-1
          FROM radix_chunks,wide_word WHERE pos<=length(digits)
        ), chunks(n,v) AS MATERIALIZED (
          SELECT chunk,unit FROM radix_chunks,wide_word WHERE pos>1 AND (pos-1)%stride=length(digits)%stride
        ), converted(n,limbs) AS (
          SELECT 0,CAST('000000000000' AS BLOB) FROM wide_word UNION ALL
          SELECT converted.n+1,CAST((WITH RECURSIVE addition(i,carry,part) AS (
            SELECT length(limbs),chunk.v,'' UNION ALL
            SELECT i-12,(CAST(substr(limbs,i-11,12) AS INTEGER)*multiplier+carry)/1000000000000,
              printf('%012d',(CAST(substr(limbs,i-11,12) AS INTEGER)*multiplier+carry)%1000000000000)
            FROM addition WHERE i>0
          )
          SELECT CASE WHEN carry>0 THEN printf('%012d',carry) ELSE '' END ||
            (SELECT group_concat(part,'' ORDER BY i) FROM addition WHERE part<>'')
          FROM addition WHERE i=0) AS BLOB)
          FROM converted JOIN chunks chunk ON chunk.n=converted.n+1 CROSS JOIN wide_word
        ), expanded_radix(value) AS (
          SELECT CASE WHEN negative THEN '-' ELSE '' END || ltrim(CAST(limbs AS TEXT),'0')
          FROM converted,wide_word ORDER BY n DESC LIMIT 1
        )
        """;
}
