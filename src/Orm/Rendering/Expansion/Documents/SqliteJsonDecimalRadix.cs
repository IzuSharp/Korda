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
        ), converted(negative,radix,digits,stride,multiplier,pos,width,limbs) AS (
          SELECT negative,radix,digits,stride,multiplier,1,(length(digits)-1)%stride+1,CAST('000000000000' AS BLOB)
          FROM wide_word UNION ALL
          SELECT negative,radix,digits,stride,multiplier,pos+width,stride,CAST((WITH RECURSIVE unit(k,val) AS (
            VALUES (0,0) UNION ALL
            SELECT k+1,val*radix+instr('0123456789abcdef',CAST(substr(digits,pos+k,1) AS TEXT))-1 FROM unit WHERE k<width
          ), addition(i,carry,part) AS (
            SELECT length(limbs),val,'' FROM unit WHERE k=width UNION ALL
            SELECT i-12,(CAST(substr(limbs,i-11,12) AS INTEGER)*multiplier+carry)/1000000000000,
              printf('%012d',(CAST(substr(limbs,i-11,12) AS INTEGER)*multiplier+carry)%1000000000000)
            FROM addition WHERE i>0
          )
          SELECT group_concat((CASE WHEN i=0 AND carry>0 THEN printf('%012d',carry) ELSE '' END)||part,'' ORDER BY i)
          FROM addition WHERE part<>'') AS BLOB)
          FROM converted WHERE pos<=length(digits)
        ), expanded_radix(value) AS (
          SELECT CASE WHEN negative THEN '-' ELSE '' END || ltrim(CAST(limbs AS TEXT),'0')
          FROM converted WHERE pos>length(digits)
        )
        """;
}
