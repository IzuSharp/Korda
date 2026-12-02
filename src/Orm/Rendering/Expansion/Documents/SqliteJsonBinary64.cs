namespace Korda.Orm;

internal static class SqliteJsonBinary64
{
    // JSON_QUERY converts the serialized item. SQLite REAL rounds decimal text
    // differently at some half-way boundaries. Keep the lexeme until the final
    // nearest-even rounding and use a BLOB for the caller's ON ERROR marker.
    internal static readonly string QueryNumber = $$"""
        CASE WHEN typeof(j ->> '$')='integer' THEN CAST((j ->> '$') AS REAL)
        ELSE coalesce((WITH RECURSIVE
          item_input(j) AS (SELECT trim(j,char(9,10,13,32))),
          {{SqliteJsonIntegerWriter.DecimalInput("item_input")}},
          normalized(digits,magnitude) AS (
            SELECT coefficient,length(coefficient)-1+min(1099511627776,max(-1099511627776,exponent))-fraction
            FROM decimal_parts
          ),
          -- A binary64 midpoint has at most 768 significant decimal digits
          -- (a 54-bit integer times at most 5^1075). A nonzero tail breaks ties.
          bounded(digits,magnitude,sticky) AS (
            SELECT rtrim(substr(digits,1,800),'0'),magnitude,rtrim(substr(digits,801),'0')<>''
            FROM normalized WHERE digits<>'' AND magnitude BETWEEN -324 AND 308
          ),
          -- Use log2(10) in fixed point to select a scale with a guard bit.
          -- The integral part at that scale fits a signed 64-bit integer.
          params(digits,binary_exp,decimal_exp,sticky) AS (
            SELECT digits,max(-1074,((magnitude*217706)>>16)-53),magnitude-length(digits)+1,sticky FROM bounded
          ),
          factors(step,remaining,factor) AS (
            SELECT 0,abs(binary_exp),1 FROM params
            UNION ALL
            SELECT step+1,remaining-min(remaining,CASE WHEN binary_exp<0 THEN 14 ELSE 6 END),
              CASE WHEN binary_exp<0 THEN 1<<min(remaining,14) WHEN remaining>=6 THEN 15625
                   WHEN remaining=5 THEN 3125 WHEN remaining=4 THEN 625 WHEN remaining=3 THEN 125
                   WHEN remaining=2 THEN 25 ELSE 5 END
            FROM factors,params WHERE remaining>0
          ),
          -- Compute digits / 2^binary_exp using only integer arithmetic. For
          -- positive exponents multiply by 5^exp and move the decimal point.
          -- Every factor divides 10^14, so the carry fits in the adjacent limb.
          product(step,limbs) AS (
            SELECT 0,substr('00000000000000',1,(14-length(digits)%14)%14)||digits FROM params
            UNION ALL
            SELECT f.step,CASE WHEN CAST(substr(limbs,1,14) AS INTEGER)*factor>=100000000000000
              THEN printf('%014d',CAST(substr(limbs,1,14) AS INTEGER)*factor/100000000000000) ELSE '' END ||
              (WITH RECURSIVE offsets(pos) AS (
                  VALUES(1) UNION ALL SELECT pos+14 FROM offsets WHERE pos+14<=length(limbs)
                )
                SELECT group_concat(printf('%014d',CAST(substr(limbs,pos,14) AS INTEGER)*factor%100000000000000
                  +CAST(substr(limbs,pos+14,14) AS INTEGER)*factor/100000000000000),'' ORDER BY pos) FROM offsets)
            FROM product JOIN factors f ON f.step=product.step+1
          ),
          magnitude(digits,scale,binary_exp,sticky) AS (
            SELECT ltrim(limbs,'0'),decimal_exp-max(binary_exp,0),binary_exp,sticky
            FROM product JOIN factors USING(step),params WHERE remaining=0
          ),
          split(whole,fraction,binary_exp,sticky) AS (
            SELECT CAST(substr(digits||substr('00000000000000000000',1,max(0,scale)),1,max(0,length(digits)+scale)) AS INTEGER),
              CASE WHEN length(digits)+scale<0 THEN '0'||digits WHEN scale<0 THEN substr(digits,length(digits)+scale+1) ELSE '' END,
              binary_exp,sticky FROM magnitude
          ),
          shifts(whole,fraction,binary_exp,sticky,bits) AS (
            SELECT whole,fraction,binary_exp,sticky,
              CASE WHEN whole>=1<<57 THEN 5 WHEN whole>=1<<56 THEN 4 WHEN whole>=1<<55 THEN 3
                   WHEN whole>=1<<54 THEN 2 WHEN whole>=1<<53 THEN 1 ELSE 0 END FROM split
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
          SELECT CASE WHEN coefficient='' THEN 0.0 ELSE
            (SELECT CASE WHEN negative THEN -value ELSE value END FROM scaled
             WHERE exponent=0 AND value>0 AND value<=1.7976931348623157e308) END FROM decimal_parts),X'01') END
        """;
}
