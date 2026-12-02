namespace Korda.Orm;

internal static class SqliteJsonFilterComparison
{
    // A lax comparison unwraps a current array one further level. Any true pair
    // wins. If no pair matches, a type mismatch produces unknown. No pairs is false.
    internal static string State(string item, bool strict)
    {
        string kinds = strict ? "SELECT json_type(" + item + ") AS kind" :
            "SELECT CASE WHEN json_type(" + item + ")='array' THEN json_type((" + item +
            ") -> CAST(k.key AS INTEGER)) ELSE json_type(" + item + ") END AS kind " +
            "FROM json_each(CASE WHEN json_type(" + item + ")='array' THEN " + item + " ELSE '[0]' END) k";
        return $$"""
            (SELECT coalesce(max(CASE
              WHEN kind=substr(s.p,2) THEN CASE WHEN substr(s.p,1,1)='=' THEN 2 ELSE 0 END
              WHEN kind='null' OR substr(s.p,2)='null' OR kind IN ('true','false')
                THEN CASE WHEN substr(s.p,1,1)='=' THEN 0 ELSE 2 END
              ELSE 1 END),0) FROM ({{kinds}}))
            """;
    }
}
