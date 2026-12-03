namespace Korda.Orm;

internal sealed record SqliteJsonDecimalResult(int? Precision, int Scale)
{
    internal static SqliteJsonDecimalResult? For(SqlTypeDescriptor type)
    {
        if (type.Id.Value != "decimal") return null;
        if (type == SqlTypes.Decimal.Descriptor || type == SqlTypes.NullableDecimal.Descriptor) return new(null, 0);
        if (type.Facets.Precision is not int precision || precision is < 1 or > 28) return null;
        if (type.Facets.Scale is not int scale)
            return type == SqlTypes.Decimal.Precision(precision).Descriptor ||
                   type == SqlTypes.NullableDecimal.Precision(precision).Descriptor ? new(precision, 0) : null;
        if (scale < 0 || scale > precision) return null;
        return type == SqlTypes.Decimal.Precision(precision, scale).Descriptor ||
               type == SqlTypes.NullableDecimal.Precision(precision, scale).Descriptor ? new(precision, scale) : null;
    }

    // Keep JSON numbers in decimal digits so SQLite REAL never chooses a
    // rounding side. JSON_QUERY coerces the serialized token, including null.
    // A proven numeric JSON_VALUE preserves an SQL NULL for a selected null.
    internal void Write(bool query, ISqlWriter writer)
    {
        if (Precision is not int limit)
        {
            WriteUnbounded(query, writer);
            return;
        }
        string precision = limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string scale = Scale.ToString(System.Globalization.CultureInfo.InvariantCulture);
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {{(query ? 1 : 0)}}
            WHEN json_type(j) NOT IN ('integer','real') THEN 1 ELSE
            coalesce((WITH item_input(j) AS (SELECT j),
              {{SqliteJsonIntegerWriter.DecimalInput("item_input")}},
              position(negative,digits,cut) AS (
                SELECT negative,coefficient,length(coefficient)+exponent-fraction+{{scale}} FROM decimal_parts
                WHERE exponent BETWEEN fraction-16383 AND 1073741823 AND
                  (coefficient='' OR length(coefficient)+exponent-fraction<={{precision}}-{{scale}})
              ), kept(negative,magnitude,carry) AS (
                SELECT negative,CASE WHEN digits='' OR cut<=0 THEN '' ELSE substr(digits,1,cut)||
                    replace(hex(zeroblob(max(0,cut-length(digits)))),'00','0') END,
                  cut>=0 AND substr(digits,cut+1,1)>='5' FROM position
              ), rounded(negative,magnitude) AS (
                SELECT negative,CASE WHEN NOT carry THEN magnitude ELSE
                  (CASE WHEN prefix='' THEN '1' ELSE substr(prefix,1,length(prefix)-1)||
                    (CAST(substr(prefix,-1) AS INTEGER)+1) END)||
                  replace(hex(zeroblob(length(magnitude)-length(prefix))),'00','0') END
                FROM (SELECT *,rtrim(magnitude,'9') AS prefix FROM kept)
              ), result(negative,digits,point) AS (
                SELECT negative,rtrim(magnitude,'0'),length(magnitude)-{{scale}} FROM rounded
                WHERE length(magnitude)<={{precision}}
              )
              SELECT {{CanonicalValue}} FROM result),1) END
            """);
    }

    // NUMERIC's original display scale is part of the PostgreSQL CLR reader's
    // range check. Preserve out-of-range numeric text so the SQLite codec
    // rejects it on Read, after SQL/JSON has selected a valid numeric result.
    private static void WriteUnbounded(bool query, ISqlWriter writer) => writer.Write($$"""
        CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {{(query ? 1 : 0)}}
          WHEN json_type(j) NOT IN ('integer','real') THEN 1 ELSE
          coalesce((WITH item_input(j) AS (SELECT j),
            {{SqliteJsonNumericStep.SplitDecimal}},
            wire(negative,whole,tail,coefficient) AS (
              SELECT negative,whole,tail,ltrim(whole||tail,'0') FROM split
            ), result(negative,whole,tail,coefficient,digits,point) AS (
              SELECT negative,whole,tail,coefficient,rtrim(coefficient,'0'),length(coefficient)-length(tail) FROM wire
            )
            SELECT CASE WHEN length(tail)<=28 AND (length(coefficient)<29 OR
                length(coefficient)=29 AND coefficient COLLATE BINARY<='79228162514264337593543950335')
              THEN {{CanonicalValue}} ELSE CASE WHEN negative AND digits<>'' THEN '-' ELSE '' END||
                whole||CASE WHEN tail='' THEN '' ELSE '.'||tail END END FROM result),1) END
        """);

    private const string CanonicalValue = """
        CASE WHEN negative AND digits<>'' THEN '-' ELSE '' END ||
        CASE WHEN digits='' THEN '0'
             WHEN point<=-4 THEN substr(digits,1,1) ||
               CASE WHEN length(digits)>1 THEN '.'||substr(digits,2) ELSE '' END ||
               'E-'||printf('%02d',1-point)
             WHEN point<=0 THEN '0.'||replace(hex(zeroblob(-point)),'00','0')||digits
             WHEN point<length(digits) THEN substr(digits,1,point)||'.'||substr(digits,point+1)
             ELSE digits||replace(hex(zeroblob(point-length(digits))),'00','0') END
        """;
}
