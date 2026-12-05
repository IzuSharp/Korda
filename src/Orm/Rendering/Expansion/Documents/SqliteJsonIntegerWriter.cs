namespace Korda.Orm;

internal static class SqliteJsonIntegerWriter
{
    internal static (string Minimum, string Maximum)? Bounds(SqlTypeDescriptor type)
    {
        if (type == SqlTypes.NullableInt8.Descriptor || type == SqlTypes.Int8.Descriptor) return ("-128", "127");
        if (type == SqlTypes.NullableUInt8.Descriptor || type == SqlTypes.UInt8.Descriptor) return ("0", "255");
        if (type == SqlTypes.NullableUInt16.Descriptor || type == SqlTypes.UInt16.Descriptor) return ("0", "65535");
        if (type == SqlTypes.NullableUInt32.Descriptor || type == SqlTypes.UInt32.Descriptor) return ("0", "4294967295");
        if (type == SqlTypes.NullableInt16.Descriptor || type == SqlTypes.Int16.Descriptor) return ("-32768", "32767");
        if (type == SqlTypes.NullableInt32.Descriptor || type == SqlTypes.Int32.Descriptor) return ("-2147483648", "2147483647");
        if (type == SqlTypes.NullableInt64.Descriptor || type == SqlTypes.Int64.Descriptor) return ("-9223372036854775808", "9223372036854775807");
        return null;
    }

    internal static bool FitsSqliteInteger(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool dynamicPath) =>
        EndsInInteger(steps, includeInt64: true) || IntegralConstructor(document, steps, dynamicPath);

    internal static bool EndsInInteger(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool includeInt64)
    {
        // Filters retain the original item. The final transforming step fixes its range.
        for (int index = steps.Count - 1; index >= 0; index--)
        {
            var step = steps[index];
            if (!SqliteJsonFilter.IsFilter(step))
                return step.Kind is 's' or 'i' || includeInt64 && step.Kind == 'l';
        }
        return false;
    }

    internal static bool IntegralConstructor(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool dynamicPath)
    {
        // JSON1 serializes a signed INTEGER without converting to REAL. A
        // non-transforming selector may retain integers, JSON null or containers.
        if ((dynamicPath || steps.All(step => step.Kind is '.' or '[' or '*' or 'o' or 'r' || SqliteJsonFilter.IsFilter(step))) &&
            SqliteJsonFixedInput.EveryScalarLeaf(document, Integer)) return true;
        return !dynamicPath && SelectsIntegralScalar(document, steps);
    }

    internal static bool SelectsIntegralScalar(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps) =>
        SqliteJsonFixedInput.EveryBranch(document, branch =>
        {
            var item = SqliteJsonFixedInput.Select(branch, steps, allowScalarFilters: true, allowScalarChoices: true);
            return item is not null && SqliteJsonFixedInput.EveryBranch(item, Integer);
        });

    internal static bool IntegerArraySequence(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool dynamicPath) =>
        (dynamicPath || steps.All(step => step.Kind is '.' or '[' or '*' or 'o' or 'r' || SqliteJsonFilter.IsFilter(step))) &&
        SqliteJsonFixedInput.EveryBranch(document, IntegerArrays);

    private static bool IntegerArrays(SqlNode value) =>
        value is JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null } array
            ? array.Arguments.All(item => SqliteJsonFixedInput.EveryBranch(item, IntegerArrays))
            : Integer(value);

    // The interval reader skips array punctuation. A single integer is a seconds
    // field, repeated integers specify that field twice, and JSON null is invalid.
    internal static void WriteIntervalArray(string item, ISqlWriter writer)
    {
        writer.Write("CASE WHEN " + item + " IS NULL THEN NULL ELSE (SELECT CASE WHEN count(atom)=1 AND " +
            "count(*) FILTER (WHERE type NOT IN ('integer','array'))=0 AND " +
            "max(atom) BETWEEN -9223372036854 AND 9223372036854 THEN CAST(max(atom)*1000000 AS TEXT) " +
            "ELSE 1 END FROM json_tree(" + item + ")) END");
    }

    private static bool Integer(SqlNode value) => value is LiteralNode or ParameterNode { ConversionId: null } &&
        SqlSemanticBuilder.RelationalFieldType(value) is { } type && Bounds(type).HasValue;

    internal static void WriteInterval(bool query, bool constructed, ISqlWriter writer)
    {
        writer.Write("CASE WHEN j IS NULL THEN NULL ");
        if (constructed)
        {
            // JSON_VALUE preserves a selected JSON null. A serialized container or
            // JSON null is an elapsed conversion error in the admitted QUERY shapes.
            if (!query) writer.Write("WHEN j='null' THEN 0 ");
            writer.Write("WHEN json_type(j)<>'integer' THEN 1 ");
        }
        // Inside PostgreSQL's interval range the checked TimeSpan reader still
        // owns any narrower CLR overflow. Outside it the SQL error policy applies.
        writer.Write("WHEN CAST(j AS INTEGER) BETWEEN -9223372036854 AND 9223372036854 " +
            "THEN CAST(CAST(j AS INTEGER) * 1000000 AS TEXT) ELSE 1 END");
    }

    internal static readonly string DecimalParts = DecimalInput(null);

    internal static string DecimalInput(string? source) => $$"""
        number(mantissa,exponent) AS (
          SELECT CASE WHEN marker = 0 THEN j ELSE substr(j,1,marker-1) END,
                 CASE WHEN marker = 0 THEN 0 ELSE CAST(substr(j,marker+1) AS INTEGER) END
          FROM (SELECT {{(source is null ? "" : "j,")}}instr(lower(j),'e') AS marker{{(source is null ? "" : " FROM " + source)}}) WHERE json_type(j) IN ('integer','real')
        ),
        decimal_parts(negative,coefficient,exponent,fraction) AS (
          SELECT substr(mantissa,1,1) = '-',ltrim(replace(ltrim(mantissa,'-'),'.',''),'0'),exponent,
                 CASE WHEN instr(mantissa,'.') = 0 THEN 0 ELSE length(mantissa)-instr(mantissa,'.') END FROM number
        )
        """;

    internal const string IntegerString = """
        sign(kind,negative,word) AS (
          SELECT kind, substr(word,1,1) = '-', CASE WHEN substr(word,1,1) IN ('+','-') THEN substr(word,2) ELSE word END FROM atom
        ),
        string(negative,radix,word) AS (
          SELECT negative, CASE substr(word,1,2) WHEN '0x' THEN 16 WHEN '0b' THEN 2 WHEN '0o' THEN 8 ELSE 10 END,
                 CASE WHEN substr(word,1,2) IN ('0x','0b','0o') THEN substr(word,3) ELSE word END FROM sign WHERE kind = 'text'
        )
        """;

    internal const string StringDigits = """
        SELECT negative,radix,replace(word,'_','') FROM string
        WHERE length(word) > 0 AND instr(word,char(0)) = 0 AND instr(word,'__') = 0 AND substr(word,-1) <> '_'
          AND (radix <> 10 OR substr(word,1,1) <> '_') AND word NOT GLOB (CASE radix
               WHEN 2 THEN '*[^01_]*' WHEN 8 THEN '*[^0-7_]*' WHEN 10 THEN '*[^0-9_]*' ELSE '*[^0-9a-f_]*' END)
        """;

    internal static string IntegerScan((string Minimum, string Maximum) range) => $$"""
        magnitude(negative,radix,digits,bound) AS (
          SELECT negative,radix,ltrim(digits,'0'),CASE WHEN negative THEN {{range.Minimum}} ELSE -{{range.Maximum}} END FROM numeral
        ),
        scan(value,step,negative,radix,digits,bound) AS (
          SELECT 0,1,negative,radix,digits,bound FROM magnitude
          WHERE length(digits) <= CASE radix WHEN 2 THEN 64 WHEN 8 THEN 22 WHEN 10 THEN 19 ELSE 16 END
          UNION ALL
          SELECT value*radix - (instr('0123456789abcdef',substr(digits,step,1))-1),step+1,negative,radix,digits,bound FROM scan
          WHERE step <= length(digits) AND value >= (bound + (instr('0123456789abcdef',substr(digits,step,1))-1)) / radix
        )
        """;

    // A JSON number must have no remaining fractional scale. SQL integer input also
    // permits signed strings, digit separators and explicit binary, octal or hex prefixes.
    // Accumulating negatively admits the signed minimum without overflowing a SQLite INTEGER.
    // The bound is tested before each step and the scan admits at most 64 significant digits.
    internal static void Write((string Minimum, string Maximum) range, ISqlWriter writer) => writer.Write(Value(range));

    internal static string Value((string Minimum, string Maximum) range) => $$"""
        CASE WHEN j IS NULL THEN NULL WHEN json_type(j) = 'null' THEN 0
        WHEN json_type(j) NOT IN ('text','integer','real') THEN 1
        ELSE (WITH RECURSIVE
          atom(kind,word) AS (
            SELECT json_type(j), CASE WHEN json_type(j) = 'text' THEN lower(trim(j ->> '$', char(9,10,11,12,13,32))) ELSE lower(j) END
          ),
          {{DecimalParts}},
          {{IntegerString}},
          numeral(negative,radix,digits) AS (
            SELECT negative,10,CASE WHEN coefficient = '' THEN '0' ELSE coefficient || substr('0000000000000000000',1,exponent-fraction) END
            FROM decimal_parts WHERE exponent >= fraction AND (coefficient = '' OR (length(coefficient) <= 19 AND exponent <= fraction + 19 - length(coefficient)))
            UNION ALL
            {{StringDigits}}
          ),
          {{IntegerScan(range)}}
        SELECT coalesce((SELECT CAST(CASE WHEN negative THEN value ELSE -value END AS TEXT) FROM scan WHERE step > length(digits) AND value >= bound),1))
        END
        """;
}
