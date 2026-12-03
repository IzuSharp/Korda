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
    internal void Write(bool query, bool includeStrings, ISqlWriter writer)
    {
        if (Precision is not int limit)
        {
            WriteUnbounded(query, includeStrings, writer);
            return;
        }
        // NaN is a valid SQL NUMERIC even with a typmod. Return its wire text so
        // the decimal reader owns that failure. Infinities exceed a finite typmod.
        string kinds = includeStrings ? "'integer','real','text'" : "'integer','real'";
        string special = includeStrings ? "WHEN json_type(j)='text' AND instr(j ->> '$',char(0))=0 AND lower(trim(j ->> '$',char(9,10,11,12,13,32)))='nan' THEN 'NaN'" : "";
        string input = includeStrings ? SqliteJsonDecimalString.FiniteInput : "item_input(j) AS (SELECT j)";
        string minimumExponent = includeStrings ? "CASE WHEN json_type(j)='text' THEN -1073741823 ELSE fraction-16383 END" : "fraction-16383";
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {{(query ? 1 : 0)}}
            {{special}} WHEN json_type(j) NOT IN ({{kinds}}) THEN 1 ELSE
            coalesce((WITH RECURSIVE {{input}},
              {{BoundedParts(limit, minimumExponent)}}
              SELECT {{CanonicalValue}} FROM result),1) END
            """);
    }

    // A selected SQL DEFAULT is coerced to the target typmod independently of
    // the input item. Materialize it once within that outcome's lazy branch.
    internal void WriteFallback(SqlNode value, ISqlWriter writer)
    {
        if (Precision is not int limit)
        {
            writer.Visit(value, 0);
            return;
        }
        writer.Write("(WITH decimal_default(v) AS MATERIALIZED (SELECT ");
        writer.Visit(value, 0);
        writer.Write($$"""
            ) SELECT CASE WHEN v IS NULL THEN NULL ELSE coalesce((WITH item_input(j) AS (SELECT CAST(v AS TEXT)),
              {{BoundedParts(limit, "fraction-16383")}}
              SELECT {{CanonicalValue}} FROM result),json('numeric default exceeds precision')) END FROM decimal_default)
            """);
    }

    private string BoundedParts(int limit, string minimumExponent)
    {
        string precision = limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string scale = Scale.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $$"""
            {{SqliteJsonIntegerWriter.DecimalInput("item_input")}},
            position(negative,digits,cut) AS (
              SELECT negative,coefficient,length(coefficient)+exponent-fraction+{{scale}} FROM decimal_parts
              WHERE exponent BETWEEN {{minimumExponent}} AND 1073741823 AND
                (coefficient='' OR length(coefficient)+exponent-fraction<={{precision}}-{{scale}})
            ), kept(negative,magnitude,carry) AS (
              SELECT negative,CASE WHEN digits='' OR cut<=0 THEN '' ELSE substr(digits,1,cut)||
                  replace(hex(zeroblob(max(0,min({{precision}},cut-length(digits))))),'00','0') END,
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
            """;
    }

    // NUMERIC stores groups of four decimal digits and an independent display
    // scale. Npgsql permits trailing zeros on short magnitudes. Its eighth
    // group requires a 96-bit scaled coefficient and no extra display zeros
    // beyond the stored group. Keep rejected numerics for the codec's Read.
    // The offset 32 is divisible by four and makes both integer divisions
    // nonnegative for every scale accepted by the decimal reader (at most 28).
    private static void WriteUnbounded(bool query, bool includeStrings, ISqlWriter writer)
    {
        string input = includeStrings ? SqliteJsonDecimalString.UnboundedInput : "item_input(j) AS (SELECT j)";
        // Split the normalized word once even when the path and conversion are
        // correlated with the current document row.
        string materialized = includeStrings ? "MATERIALIZED " : "";
        string kinds = includeStrings ? "'integer','real','text'" : "'integer','real'";
        // PostgreSQL NUMERIC admits signed infinities and unsigned NaN. Keep
        // them as successful wire values so the decimal reader owns the failure.
        string nonfinite = includeStrings ? """
            WHEN json_type(j)='text' AND instr(j ->> '$',char(0))=0 AND
              lower(trim(j ->> '$',char(9,10,11,12,13,32))) IN ('nan','inf','+inf','-inf','infinity','+infinity','-infinity') THEN
              CASE lower(trim(j ->> '$',char(9,10,11,12,13,32))) WHEN 'nan' THEN 'NaN'
                WHEN '-inf' THEN '-Infinity' WHEN '-infinity' THEN '-Infinity' ELSE 'Infinity' END
            """ : "";
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {{(query ? 1 : 0)}}
              {{nonfinite}} WHEN json_type(j) NOT IN ({{kinds}}) THEN 1 ELSE
              coalesce((WITH RECURSIVE {{input}},
                {{SqliteJsonNumericStep.SplitDecimal}},
                wire(negative,whole,tail,coefficient) AS {{materialized}}(
                  SELECT negative,whole,tail,ltrim(whole||tail,'0') FROM split
                ), result(negative,whole,tail,coefficient,digits,point) AS (
                  SELECT negative,whole,tail,coefficient,rtrim(coefficient,'0'),length(coefficient)-length(tail) FROM wire
                ), physical AS (
                  SELECT *, (point+31)/4 - (point-length(digits)+32)/4+1 AS groups,
                    ((point-length(digits)+32)/4*4-32)+length(tail) AS scale_difference FROM result
                )
                SELECT CASE WHEN length(tail)<=28 AND (coefficient='' OR
                    groups<8 AND (length(whole)<29 OR length(whole)=29 AND whole COLLATE BINARY<='79228162514264337593543950335') OR
                    groups=8 AND scale_difference<=0 AND (length(coefficient)<29 OR
                      length(coefficient)=29 AND coefficient COLLATE BINARY<='79228162514264337593543950335'))
                  THEN {{CanonicalValue}} ELSE CASE WHEN negative AND digits<>'' THEN '-' ELSE '' END||
                    whole||CASE WHEN tail='' THEN '' ELSE '.'||tail END END FROM physical),1) END
            """);
    }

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
