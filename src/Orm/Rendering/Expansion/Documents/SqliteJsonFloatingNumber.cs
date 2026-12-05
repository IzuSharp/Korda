namespace Korda.Orm;

internal static class SqliteJsonFloatingNumber
{
    // JSON_QUERY converts the serialized item. SQLite REAL rounds decimal text
    // differently at some half-way boundaries. Keep the lexeme until the final
    // nearest-even rounding and use a BLOB for the caller's ON ERROR marker.
    internal static readonly string Double = Value(single: false);
    internal static readonly string Single = Value(single: true);

    internal static readonly string ScalarDouble = Value(single: false, scalar: true);
    internal static readonly string ScalarSingle = Value(single: true, scalar: true);

    internal static readonly string StoredDouble = Value(single: false, scalar: true, stored: true);
    internal static readonly string StoredSingle = Value(single: true, scalar: true, stored: true);

    // A JSON INTEGER holds the exact Int64. Casting through a double first can
    // round a value onto a binary32 midpoint. Shift the signed integer directly
    // and break ties on the retained mantissa, including Int64.MinValue.
    internal const string IntegralSingle = """
        (WITH RECURSIVE
          integral_input(n) AS (SELECT j ->> '$'),
          magnitude(n,m,bits) AS (
            SELECT n,CASE WHEN n < 0 THEN ~n ELSE n END,0 FROM integral_input
            UNION ALL SELECT n,m >> 1,bits+1 FROM magnitude WHERE m>=16777216
          ),
          retained(q,unit,remainder) AS (
            SELECT n >> bits,1 << bits,n & ((1 << bits)-1) FROM magnitude WHERE m<16777216
          )
          SELECT CAST(q+CASE WHEN unit>1 AND (remainder>unit/2 OR (remainder=unit/2 AND (q & 1)=1))
            THEN 1 ELSE 0 END AS REAL)*unit FROM retained)
        """;

    private static string Value(bool single, bool scalar = false, bool stored = false)
    {
        int precision = single ? 24 : 53;
        string lexeme = scalar ? "CASE json_type(j) WHEN 'text' THEN j ->> '$' ELSE j END" : "j";
        string input = stored ? SqliteJsonStoredFloat.Input : $"item_input(j) AS (SELECT trim({lexeme},char(9,10,13,32)))";
        // SQL/JSON parses a JSON number as NUMERIC, whose zero has no sign.
        // A selected string is parsed by the floating input routine and retains -0.
        string zero = scalar ? "CASE WHEN negative AND json_type(j)='text' THEN -0.0 ELSE 0.0 END" : "0.0";
        string integerRange = single ? " AND (j ->> '$') BETWEEN -16777216 AND 16777216" : "";
        string maxFinite = single ? "3.4028234663852886e38" : "1.7976931348623157e308";
        return FormattableString.Invariant($$"""
        CASE WHEN typeof(j ->> '$')='integer'{{integerRange}} THEN CAST((j ->> '$') AS REAL)
        ELSE coalesce((WITH RECURSIVE
          {{input}},
          {{SqliteJsonIntegerWriter.DecimalInput("item_input")}},
          normalized(digits,magnitude) AS (
            SELECT coefficient,length(coefficient)-1+min(1099511627776,max(-1099511627776,exponent))-fraction
            FROM decimal_parts
          ),
          -- A binary64 midpoint has at most 768 significant decimal digits
          -- (a 54-bit integer times at most 5^1075). A nonzero tail breaks ties.
          bounded(digits,magnitude,sticky) AS (
            SELECT rtrim(substr(digits,1,800),'0'),magnitude,rtrim(substr(digits,801),'0')<>''
            FROM normalized WHERE digits<>'' AND magnitude BETWEEN {{(single ? -46 : -324)}} AND {{(single ? 38 : 308)}}
          ),
          -- Use log2(10) in fixed point to select a scale with a guard bit.
          -- The integral part at that scale fits a signed 64-bit integer.
          params(digits,binary_exp,decimal_exp,sticky) AS (
            SELECT digits,max({{(single ? -149 : -1074)}},((magnitude*217706)>>16)-{{precision}}),magnitude-length(digits)+1,sticky FROM bounded
          ),
          passes(digits,binary_exp,stride,full_factor) AS (
            SELECT digits,binary_exp,CASE WHEN binary_exp<0 THEN 14 ELSE 6 END,
                   CASE WHEN binary_exp<0 THEN 16384 ELSE 15625 END FROM params
          ),
          -- Compute digits / 2^binary_exp using only integer arithmetic. For
          -- positive exponents multiply by 5^exp and move the decimal point.
          -- Every factor divides 10^14, so the carry fits in the adjacent limb.
          product(remaining,limbs,factor,full_factor) AS (
            SELECT (abs(binary_exp)+stride-1)/stride,substr('00000000000000',1,(14-length(digits)%14)%14)||digits,
              CASE WHEN abs(binary_exp)%stride=0 THEN full_factor
                   WHEN binary_exp<0 THEN 1<<(abs(binary_exp)%stride)
                   ELSE CASE binary_exp%stride WHEN 1 THEN 5 WHEN 2 THEN 25 WHEN 3 THEN 125
                          WHEN 4 THEN 625 ELSE 3125 END END,full_factor FROM passes
            UNION ALL
            SELECT remaining-1,CASE WHEN CAST(substr(limbs,1,14) AS INTEGER)*factor>=100000000000000
              THEN printf('%014d',CAST(substr(limbs,1,14) AS INTEGER)*factor/100000000000000) ELSE '' END ||
              (WITH RECURSIVE offsets(pos) AS (
                  VALUES(1) UNION ALL SELECT pos+14 FROM offsets WHERE pos+14<=length(limbs)
                ), limbs_at(pos,high,low) AS (
                  SELECT pos,CAST(substr(limbs,pos,14) AS INTEGER)*factor,
                    CAST(substr(limbs,pos+14,14) AS INTEGER)*factor FROM offsets
                )
                SELECT group_concat(printf('%014d',high%100000000000000+low/100000000000000),'' ORDER BY pos) FROM limbs_at),full_factor,full_factor
            FROM product WHERE remaining>0
          ),
          magnitude(digits,scale,binary_exp,sticky) AS (
            SELECT ltrim(limbs,'0'),decimal_exp-max(binary_exp,0),binary_exp,sticky
            FROM product,params WHERE remaining=0
          ),
          split(whole,fraction,binary_exp,sticky) AS (
            SELECT CAST(substr(digits||substr('00000000000000000000',1,max(0,scale)),1,max(0,length(digits)+scale)) AS INTEGER),
              CASE WHEN length(digits)+scale<0 THEN '0'||digits WHEN scale<0 THEN substr(digits,length(digits)+scale+1) ELSE '' END,
              binary_exp,sticky FROM magnitude
          ),
          shifts(whole,fraction,binary_exp,sticky,bits) AS (
            SELECT whole,fraction,binary_exp,sticky,
              CASE WHEN whole>=1<<{{precision + 4}} THEN 5 WHEN whole>=1<<{{precision + 3}} THEN 4 WHEN whole>=1<<{{precision + 2}} THEN 3
                   WHEN whole>=1<<{{precision + 1}} THEN 2 WHEN whole>=1<<{{precision}} THEN 1 ELSE 0 END FROM split
          ),
          rounding(mantissa,bits,binary_exp,fraction,sticky,remainder,half) AS (
            SELECT whole>>bits,bits,binary_exp,fraction,sticky,whole&((1<<bits)-1),1<<(bits-1) FROM shifts
          ),
          scaled(value,exponent) AS (
            SELECT CAST(mantissa+CASE WHEN bits=0 THEN substr(fraction,1,1)>'5' OR
              (substr(fraction,1,1)='5' AND ((mantissa&1) OR sticky OR rtrim(substr(fraction,2),'0')<>''))
              ELSE remainder>half OR (remainder=half AND ((mantissa&1) OR sticky OR rtrim(fraction,'0')<>'')) END AS REAL),
              binary_exp+bits FROM rounding
            UNION ALL
            SELECT CASE WHEN exponent<0 THEN value/(1<<min(-exponent,32)) ELSE value*(1<<min(exponent,32)) END,
              CASE WHEN exponent<0 THEN min(0,exponent+32) ELSE max(0,exponent-32) END FROM scaled WHERE exponent<>0
          )
          SELECT CASE WHEN coefficient='' THEN {{zero}} ELSE
            (SELECT CASE WHEN negative THEN -value ELSE value END FROM scaled
             WHERE exponent=0 AND value>0 AND value<={{maxFinite}}) END FROM decimal_parts
          {{(stored ? SqliteJsonStoredFloat.Specials(single) : "")}}),X'01') END
        """);
    }
}
