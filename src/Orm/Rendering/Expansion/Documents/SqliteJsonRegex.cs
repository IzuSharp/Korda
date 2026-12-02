namespace Korda.Orm;

internal static class SqliteJsonRegex
{
    internal static bool IsMatch(string path) => path[0] is '^' or '$' or '#' or '~';

    // SQLite JSON1 has no regex engine. Literal expressions with optional start
    // and end anchors have an exact case-sensitive lowering. The SQL/JSON q flag
    // quotes every character, including anchors and other regex metacharacters.
    internal static string? Parse(string pattern, string flags)
    {
        if (flags == "q") return "~" + pattern;
        if (flags.Length != 0) return null;
        bool start = pattern.StartsWith('^');
        bool end = pattern.EndsWith('$');
        int first = start ? 1 : 0;
        int length = pattern.Length - first - (end ? 1 : 0);
        string literal = pattern.Substring(first, length);
        if (literal.AsSpan().IndexOfAny("[](){}.*+?|\\^$") >= 0) return null;
        char kind = (start, end) switch { (true, true) => '#', (true, false) => '^', (false, true) => '$', _ => '~' };
        return kind + literal;
    }

    internal static string State(string item, bool strict, bool member)
    {
        string input = SqliteJsonOrderedComparison.Operands(item, strict, member, out string members);
        // Anchors compare whole code units and preserve embedded NUL. instr()
        // compares case-sensitive strings independently of the column collation.
        return $$"""
            (WITH RECURSIVE {{members}}items(i,j) AS MATERIALIZED ({{input}}),
              needle(op,raw,bytes) AS (SELECT substr(s.p,1,1),substr(s.p,2),CAST(substr(s.p,2) AS BLOB)),
              words(kind,value) AS (SELECT json_type(j),j ->> '$' FROM items)
             SELECT coalesce(max(CASE WHEN kind IS NULL OR kind<>'text' THEN 1 ELSE
               2*CASE op WHEN '#' THEN CAST(value AS BLOB)=bytes
                 WHEN '^' THEN length(bytes)=0 OR substr(CAST(value AS BLOB),1,length(bytes))=bytes
                 WHEN '$' THEN length(bytes)=0 OR substr(CAST(value AS BLOB),-length(bytes))=bytes
                 ELSE instr(value,raw)>0 END END),0) FROM words CROSS JOIN needle)
            """;
    }
}
