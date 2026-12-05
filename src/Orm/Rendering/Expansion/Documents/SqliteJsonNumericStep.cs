namespace Korda.Orm;

internal static class SqliteJsonNumericStep
{
    // Use the JSON number's decimal spelling. SQLite REAL can round a fractional
    // input across an integer boundary or discard low digits in a large magnitude.
    // The reference numeric domain has up to 131072 integer and 16383 fractional
    // digits. A zero coefficient uses no integer digits even at the JSONB input
    // exponent limit of INT32_MAX / 2. Bound the magnitude before padding.
    internal static string Value(string item) =>
        "(WITH item_input(j) AS (SELECT " + item + "), " + RoundedValue + " SELECT j FROM rounded)";

    // Keep related CTEs at one level so a composed path also fits SQLite 3.45's parser.
    internal static readonly string SplitDecimal = $$"""
         {{SqliteJsonIntegerWriter.DecimalInput("item_input")}},
         decimal_magnitude(negative,digits,scale,point) AS (
           SELECT negative,coefficient,max(fraction-exponent,0),length(coefficient)+exponent-fraction
           FROM decimal_parts WHERE exponent BETWEEN fraction-16383 AND 1073741823
             AND (coefficient='' OR length(coefficient)+exponent-fraction<=131072)
         ), split(negative,whole,tail) AS (
           SELECT negative, CASE WHEN digits='' OR point<=0 THEN '0' WHEN point<=length(digits) THEN substr(digits,1,point)
                            ELSE digits||replace(hex(zeroblob(point-length(digits))),'00','0') END,
             CASE WHEN scale=0 THEN '' WHEN digits='' THEN replace(hex(zeroblob(scale)),'00','0')
                  WHEN point<0 THEN replace(hex(zeroblob(-point)),'00','0')||digits ELSE substr(digits,point+1) END
           FROM decimal_magnitude
         )
        """;

    internal static readonly string RoundedValue = SplitDecimal + """
         , rounding(negative,whole,tail,prefix,increment) AS (
           SELECT negative,whole,tail,rtrim(whole,'9'),CASE WHEN s.op IN ('i','l') THEN substr(tail,1,1)>='5' ELSE rtrim(tail,'0')<>'' AND ((s.op='f')=negative) END FROM split
         ), rounded_magnitude(negative,whole,tail,increment,magnitude) AS (
           SELECT negative,whole,tail,increment,CASE WHEN NOT increment THEN whole ELSE
             (CASE WHEN prefix='' THEN '1' ELSE substr(prefix,1,length(prefix)-1)||(CAST(substr(prefix,-1) AS INTEGER)+1) END)
             ||replace(hex(zeroblob(length(whole)-length(prefix))),'00','0')
           END FROM rounding
         ), rounded(j) AS (
           SELECT CASE WHEN s.op='b' AND tail<>'' THEN NULL
             WHEN s.op IN ('a','q') THEN CASE WHEN s.op='q' AND negative AND (whole<>'0' OR rtrim(tail,'0')<>'') THEN '-' ELSE '' END||whole||CASE WHEN tail='' THEN '' ELSE '.'||tail END
             ELSE CASE WHEN negative AND (whole<>'0' OR increment) THEN '-' ELSE '' END || magnitude
           END FROM rounded_magnitude)
        """;
}
