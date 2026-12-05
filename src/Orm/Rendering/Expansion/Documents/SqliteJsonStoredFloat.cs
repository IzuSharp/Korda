namespace Korda.Orm;

// JSON numbers reach the floating input routine as NUMERIC. A selected string
// also admits a sign, hexadecimal significand and ASCII whitespace.
internal static class SqliteJsonStoredFloat
{
    private const string ValidExponent = """
        (exponent IS NULL OR
          (CASE WHEN substr(exponent,1,1) IN ('+','-') THEN substr(exponent,2) ELSE exponent END) GLOB '[0-9]*'
          AND (CASE WHEN substr(exponent,1,1) IN ('+','-') THEN substr(exponent,2) ELSE exponent END) NOT GLOB '*[^0-9]*')
        """;

    internal const string Input = $$"""
        raw(word) AS (SELECT lower(trim(j ->> '$',char(9,10,11,12,13,32))) WHERE json_type(j)='text'),
        signed(word,negative) AS (
          SELECT CASE WHEN substr(word,1,1) IN ('+','-') THEN substr(word,2) ELSE word END,
            substr(word,1,1)='-' FROM raw WHERE instr(word,char(0))=0
        ),
        decimal_word(mantissa,exponent,negative) AS (
          SELECT CASE WHEN instr(word,'e')=0 THEN word ELSE substr(word,1,instr(word,'e')-1) END,
            CASE WHEN instr(word,'e')<>0 THEN substr(word,instr(word,'e')+1) END,negative FROM signed
        ),
        decimal_text(head,tail,exponent,negative) AS (
          SELECT CASE WHEN instr(mantissa,'.')=0 THEN mantissa ELSE substr(mantissa,1,instr(mantissa,'.')-1) END,
            CASE WHEN instr(mantissa,'.')<>0 THEN substr(mantissa,instr(mantissa,'.')+1) END,exponent,negative
          FROM decimal_word WHERE mantissa GLOB '*[0-9]*' AND mantissa NOT GLOB '*[^0-9.]*' AND mantissa NOT GLOB '*.*.*'
            AND {{ValidExponent}}
        ),
        item_input(j) AS (
          SELECT j WHERE json_type(j) IN ('integer','real')
          UNION ALL SELECT CASE WHEN negative THEN '-' ELSE '' END || coalesce(nullif(ltrim(head,'0'),''),'0') ||
            CASE WHEN length(tail)>0 THEN '.'||tail ELSE '' END || CASE WHEN exponent IS NULL THEN '' ELSE 'e'||exponent END
            FROM decimal_text
        )
        """;

    internal static string Specials(bool single)
    {
        int precision = single ? 24 : 53;
        int minimum = single ? -149 : -1074;
        int maximum = single ? 127 : 1023;
        string maxFinite = single ? "3.4028234663852886e38" : "1.7976931348623157e308";
        // The hex reader retains fifteen nibbles in a signed INTEGER. Its first
        // nibble fixes the binary order, and the rest leave at least three
        // guard bits even for binary64. Nonzero later nibbles break exact ties.
        // A SQLite REAL holds either infinity. SQLite changes every NaN to SQL
        // NULL. Reject the physical value before a policy or surrounding SQL
        // expression can mistake that loss for a JSON or database NULL.
        return FormattableString.Invariant($$"""
          UNION ALL SELECT CASE WHEN negative THEN -1e999 ELSE 1e999 END FROM signed WHERE word IN ('inf','infinity')
          UNION ALL SELECT json_extract('[]','KORDA-SQLITE-UNREPRESENTABLE-FLOAT-NAN') FROM signed
            WHERE word='nan' OR substr(word,1,4)='nan(' AND substr(word,-1)=')'
              AND substr(word,5,length(word)-5) NOT GLOB '*[^a-z0-9_]*'
          UNION ALL SELECT (WITH RECURSIVE
            hex_word(mantissa,exponent) AS (
              SELECT CASE WHEN instr(word,'p')=0 THEN substr(word,3) ELSE substr(word,3,instr(word,'p')-3) END,
                CASE WHEN instr(word,'p')<>0 THEN substr(word,instr(word,'p')+1) END
            ),
            hex_digits(digits,places,exponent) AS (
              SELECT replace(mantissa,'.',''),CASE WHEN instr(mantissa,'.')=0 THEN length(mantissa) ELSE instr(mantissa,'.')-1 END,
                min(2147483647,max(-2147483647,CAST(coalesce(exponent,'0') AS INTEGER))) FROM hex_word
              WHERE mantissa GLOB '*[0-9a-f]*' AND mantissa NOT GLOB '*[^0-9a-f.]*' AND mantissa NOT GLOB '*.*.*'
                AND {{ValidExponent}}
            ),
            nonzero(digits,offset) AS (
              SELECT ltrim(digits,'0'),4*(places-length(digits)+length(ltrim(digits,'0'))-1)+exponent FROM hex_digits
            ),
            leading(digits,offset,top) AS (
              SELECT digits,offset,CASE WHEN substr(digits,1,1)>='8' THEN 3 WHEN substr(digits,1,1)>='4' THEN 2
                WHEN substr(digits,1,1)>='2' THEN 1 ELSE 0 END FROM nonzero
            ),
            grid(head,sticky,dropbits,quantum) AS (
              SELECT substr(digits||'000000000000000',1,15),rtrim(substr(digits,16),'0')<>'',
                56+top-(offset+top-max({{minimum}},offset+top-{{precision - 1}})),max({{minimum}},offset+top-{{precision - 1}})
                FROM leading WHERE digits<>'' AND offset+top BETWEEN {{minimum - 1}} AND {{maximum}}
            ),
            packed(pos,value) AS (
              SELECT 0,0 UNION ALL SELECT pos+1,(value<<4)+instr('0123456789abcdef',substr(head,pos+1,1))-1
                FROM packed,grid WHERE pos<15
            ),
            parts(whole,lost,half,sticky,quantum) AS (
              SELECT value>>dropbits,value&((1<<dropbits)-1),1<<(dropbits-1),sticky,quantum FROM packed,grid WHERE pos=15
            ),
            scaled(v,q) AS (
              SELECT CAST(whole+(lost>half OR (lost=half AND ((whole&1) OR sticky))) AS REAL),quantum FROM parts
              UNION ALL SELECT CASE WHEN q<0 THEN v/(1<<min(-q,32)) ELSE v*(1<<min(q,32)) END,
                CASE WHEN q<0 THEN min(0,q+32) ELSE max(0,q-32) END FROM scaled WHERE q<>0
            )
            SELECT CASE WHEN digits='' THEN CASE WHEN negative THEN -0.0 ELSE 0.0 END ELSE
              (SELECT CASE WHEN negative THEN -v ELSE v END FROM scaled WHERE q=0 AND v>0 AND v<={{maxFinite}}) END FROM nonzero)
            FROM signed WHERE substr(word,1,2)='0x'
          """);
    }
}
