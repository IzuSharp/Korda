namespace Korda.Orm;

internal static class SqliteJsonStoredInteger
{
    // SQL/JSON converts the selected item to unconstrained NUMERIC first.
    // An invalid SQL number selects ON ERROR. A valid SQL number that SQLite
    // cannot represent must fail even when ON ERROR supplies a default or a
    // surrounding expression would otherwise coerce or truncate its value.
    private const string Overflow = "abs(-9223372036854775808)";

    internal static void Write(bool query, ISqlWriter writer)
    {
        string kinds = query ? "'integer','real'" : "'integer','real','text'";
        string input = query ? "item_input(j) AS (SELECT j)" : SqliteJsonDecimalString.UnboundedInput;
        string nonfinite = query ? "" : $"""
            WHEN json_type(j)='text' AND instr(j ->> '$',char(0))=0 AND
              lower(trim(j ->> '$',char(9,10,11,12,13,32))) IN ('nan','inf','+inf','-inf','infinity','+infinity','-infinity')
              THEN {Overflow}
            """;
        // Compare the original decimal digits before asking SQLite to cast.
        // A SQL INTEGER cast alone clamps overflow and accepts fractions.
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {{(query ? 1 : 0)}}
            {{nonfinite}} WHEN json_type(j) NOT IN ({{kinds}}) THEN 1 ELSE
              coalesce((WITH RECURSIVE {{input}}, {{SqliteJsonIntegerWriter.DecimalInput("item_input")}},
                magnitude(negative,coefficient,point) AS (
                  SELECT negative,coefficient,length(coefficient)+exponent-fraction FROM decimal_parts
                  WHERE exponent BETWEEN fraction-16383 AND 1073741823
                    AND (coefficient='' OR length(coefficient)+exponent-fraction<=131072)
                ), bounded(negative,coefficient,point,whole) AS (
                  SELECT negative,coefficient,point,substr(coefficient||'0000000000000000000',1,min(point,19)) FROM magnitude
                )
                SELECT CASE WHEN coefficient='' THEN '0' WHEN point<length(rtrim(coefficient,'0')) OR point>19
                  OR point=19 AND whole COLLATE BINARY>CASE WHEN negative THEN '9223372036854775808' ELSE '9223372036854775807' END
                  THEN {{Overflow}} ELSE CASE WHEN negative THEN '-' ELSE '' END||whole END FROM bounded),1) END
            """);
    }
}
