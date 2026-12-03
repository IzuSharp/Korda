namespace Korda.Orm;

internal static class SqliteJsonDecimalString
{
    // NUMERIC(p,s) accepts decimal digits with an optional point/exponent and
    // signed binary, octal and hex integers. Each supported p is at most 28.
    // Two base-10^14 limbs hold all significant radix inputs in that range.
    // Their multiplication and carry stay below the SQLite signed INTEGER limit.
    private static readonly string ParseWord = $$"""
        atom(kind,word) AS (
          SELECT json_type(j),lower(trim(j ->> '$',char(9,10,11,12,13,32))) WHERE json_type(j)='text'
        ),
        {{SqliteJsonIntegerWriter.IntegerString}},
        radix_input(negative,radix,digits) AS ({{SqliteJsonIntegerWriter.StringDigits}}),
        radix_digits(negative,radix,digits) AS (
          SELECT negative,radix,ltrim(digits,'0') FROM radix_input WHERE radix<>10
        ),
        radix_scan(negative,radix,digits,pos,high,low) AS (
          SELECT negative,radix,digits,1,0,0 FROM radix_digits WHERE length(digits)<=
            CASE radix WHEN 2 THEN 94 WHEN 8 THEN 32 ELSE 24 END
          UNION ALL
          SELECT negative,radix,digits,pos+1,
            high*radix+(low*radix+instr('0123456789abcdef',substr(digits,pos,1))-1)/100000000000000,
            (low*radix+instr('0123456789abcdef',substr(digits,pos,1))-1)%100000000000000
          FROM radix_scan WHERE pos<=length(digits)
        ),
        point_input(negative,word) AS (
          SELECT negative,replace(word,'_','') FROM string WHERE radix=10 AND instr(word,char(0))=0 AND
            substr(word,1,1)<>'_' AND substr(word,-1)<>'_' AND word NOT GLOB '*_[^0-9]*' AND word NOT GLOB '*[^0-9]_*'
        ),
        parts(negative,mantissa,exponent) AS (
          SELECT negative,CASE instr(word,'e') WHEN 0 THEN word ELSE substr(word,1,instr(word,'e')-1) END,
            CASE WHEN instr(word,'e')<>0 THEN substr(word,instr(word,'e')+1) END FROM point_input
        ),
        exponent_digits(negative,mantissa,exponent,unsigned_exponent) AS (
          SELECT negative,mantissa,exponent,CASE WHEN substr(exponent,1,1) IN ('+','-') THEN substr(exponent,2) ELSE exponent END
          FROM parts
        ),
        finite(negative,head,tail,exponent) AS (
          SELECT negative,coalesce(nullif(ltrim(CASE instr(mantissa,'.') WHEN 0 THEN mantissa ELSE substr(mantissa,1,instr(mantissa,'.')-1) END,'0'),''),'0'),
            CASE WHEN instr(mantissa,'.')<>0 THEN substr(mantissa,instr(mantissa,'.')+1) END,exponent FROM exponent_digits
          WHERE mantissa GLOB '*[0-9]*' AND mantissa NOT GLOB '*[^0-9.]*' AND mantissa NOT GLOB '*.*.*' AND
            (exponent IS NULL OR unsigned_exponent GLOB '[0-9]*' AND unsigned_exponent NOT GLOB '*[^0-9]*')
        )
        """;

    private const string ShortInputs = """
          SELECT j WHERE json_type(j) IN ('real','integer')
          UNION ALL SELECT CASE WHEN negative THEN '-' ELSE '' END||head||CASE WHEN tail IS NULL OR tail='' THEN '' ELSE '.'||tail END||
            CASE WHEN exponent IS NULL THEN '' ELSE 'e'||exponent END FROM finite
          UNION ALL SELECT CASE WHEN negative THEN '-' ELSE '' END||coalesce(nullif(ltrim(printf('%d%014d',high,low),'0'),''),'0')
            FROM radix_scan WHERE pos>length(digits)
        """;

    internal static readonly string FiniteInput = ParseWord + ", item_input(j) AS (" + ShortInputs + ")";

    internal static readonly string UnboundedInput = ParseWord + ", " + SqliteJsonDecimalRadix.Wide +
        ", item_input(j) AS (" + ShortInputs + " UNION ALL SELECT value FROM expanded_radix)";
}
