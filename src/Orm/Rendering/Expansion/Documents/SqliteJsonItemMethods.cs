namespace Korda.Orm;

internal readonly record struct SqliteJsonItemMethods(bool NeedsErrors, bool HasConversions)
{
    internal const string Opcodes = ",'a','f','c','q','b','i','l'";
    internal const string Predicate = "s.op IN ('a','f','c','q','b','i','l')";

    internal static SqliteJsonItemMethods For(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps)
    {
        bool conversions = steps.Any(step => step.Kind is 'q' or 'b' or 'i' or 'l');
        return new(conversions || steps.Any(step => step.Kind is 'a' or 'f' or 'c'), conversions);
    }

    // Integer methods round numeric items but parse string items as integer input.
    // A Boolean numeric input must have zero decimal scale and fit a signed Int32.
    internal string Value(string item) => HasConversions ? $$"""
        (WITH item_input(j) AS MATERIALIZED (SELECT {{item}}), item(kind,j) AS (
         SELECT json_type(j),j FROM item_input
        ), prepared(kind,original,j) AS MATERIALIZED (
         SELECT kind,j,CASE WHEN kind IN ('integer','real') THEN {{SqliteJsonNumericStep.Value("j")}} ELSE j END FROM item
        ), converted(kind,original,j,closed_integer) AS (
         SELECT kind,original,j,CASE WHEN s.op IN ('i','l','b') AND (kind IN ('integer','real') OR (kind='text' AND s.op<>'b')) AND j IS NOT NULL
             THEN {{SqliteJsonIntegerWriter.Value(("-9223372036854775808", "9223372036854775807"))}} END FROM prepared
        )
        SELECT CASE
         WHEN s.op IN ('a','f','c') AND kind IN ('integer','real') THEN j
         WHEN s.op='q' AND kind IN ('integer','real') AND j IS NOT NULL THEN json_quote(j)
         WHEN s.op='q' THEN CASE kind WHEN 'text' THEN original WHEN 'true' THEN '"true"' WHEN 'false' THEN '"false"' END
         WHEN s.op='b' AND kind IN ('true','false') THEN original
         WHEN s.op='b' AND kind='text' THEN (SELECT CASE
              WHEN word IN ('1','t','tr','tru','true','y','ye','yes','on') THEN 'true'
              WHEN word IN ('0','f','fa','fal','fals','false','n','no','of','off') THEN 'false' END
              FROM (SELECT lower(original ->> '$') COLLATE BINARY AS word))
         WHEN typeof(closed_integer)='text' AND (s.op='l' OR CAST(closed_integer AS INTEGER) BETWEEN -2147483648 AND 2147483647)
           THEN CASE WHEN s.op='b' THEN CASE WHEN closed_integer='0' THEN 'false' ELSE 'true' END ELSE closed_integer END
         END FROM converted)
        """ : SqliteJsonNumericStep.Value(item);
}
