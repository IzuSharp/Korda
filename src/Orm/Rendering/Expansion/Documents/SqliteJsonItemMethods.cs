namespace Korda.Orm;

internal readonly record struct SqliteJsonItemMethods(bool NeedsErrors, bool HasConversions)
{
    internal const string Opcodes = ",'a','f','c','q','b','i','l'";
    internal const string Predicate = "s.op IN ('a','f','c','q','b','i','l')";

    internal static bool ConvertsNumericItem(char kind) => kind is 'a' or 'f' or 'c' or 'q' or 'b' or 'i' or 'l';

    internal static SqliteJsonItemMethods For(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps)
    {
        bool conversions = steps.Any(step => step.Kind is 'q' or 'b' or 'i' or 'l');
        return new(conversions || steps.Any(step => ConvertsNumericItem(step.Kind)), conversions);
    }

    // Integer methods round numeric items but parse string items as integer input.
    // A Boolean numeric input must have zero decimal scale and fit a signed Int32.
    internal string Value(string item) => HasConversions ? $$"""
        (WITH RECURSIVE item_input(j) AS MATERIALIZED (SELECT {{item}}),
         item(kind,original) AS MATERIALIZED (SELECT json_type(j),j FROM item_input),
         {{SqliteJsonNumericStep.RoundedValue}},
         atom(kind,word) AS (
           SELECT kind,lower(trim(original ->> '$',char(9,10,11,12,13,32))) FROM item
           WHERE kind='text' AND s.op IN ('i','l')
         ),
         {{SqliteJsonIntegerWriter.IntegerString}},
         numeral(negative,radix,digits) AS (
           SELECT substr(j,1,1)='-',10,ltrim(j,'-') FROM rounded WHERE j IS NOT NULL AND s.op IN ('i','l','b')
           UNION ALL {{SqliteJsonIntegerWriter.StringDigits}}
         ),
         {{SqliteJsonIntegerWriter.IntegerScan(("-9223372036854775808", "9223372036854775807"))}},
         closed(j) AS (SELECT CAST(CASE WHEN negative THEN value ELSE -value END AS TEXT) FROM scan WHERE step>length(digits))
         SELECT CASE
           WHEN s.op IN ('a','f','c') THEN (SELECT j FROM rounded)
           WHEN s.op='q' AND kind IN ('integer','real') THEN (SELECT json_quote(j) FROM rounded WHERE j IS NOT NULL)
           WHEN s.op='q' THEN CASE kind WHEN 'text' THEN original WHEN 'true' THEN '"true"' WHEN 'false' THEN '"false"' END
           WHEN s.op='b' AND kind IN ('true','false') THEN original
           WHEN s.op='b' AND kind='text' THEN (SELECT CASE
             WHEN word IN ('1','t','tr','tru','true','y','ye','yes','on') THEN 'true'
             WHEN word IN ('0','f','fa','fal','fals','false','n','no','of','off') THEN 'false' END
             FROM (SELECT lower(original ->> '$') COLLATE BINARY AS word))
           ELSE (SELECT CASE WHEN s.op='b' THEN CASE WHEN j='0' THEN 'false' ELSE 'true' END ELSE j END
             FROM closed WHERE s.op='l' OR CAST(j AS INTEGER) BETWEEN -2147483648 AND 2147483647)
           END FROM item)
        """ : SqliteJsonNumericStep.Value(item);
}
