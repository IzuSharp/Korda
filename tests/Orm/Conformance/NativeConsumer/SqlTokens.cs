using System.Globalization;

namespace Korda.Orm.Conformance;

internal static class SqlTokens
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "ALL", "AND", "ANY", "AS", "ASC", "AVG", "BETWEEN", "BY", "CASE", "CAST", "COLLATE",
        "CROSS", "CURRENT", "DEFAULT", "DELETE", "DESC", "DISTINCT", "ELSE", "END", "EXCEPT",
        "EXISTS", "FALSE", "FILTER", "FIRST", "FOLLOWING", "FROM", "FULL", "GROUP", "GROUPS",
        "HAVING", "IN", "INNER", "INSERT", "INTERSECT", "INTO", "IS", "JOIN", "LAST", "LATERAL",
        "LEFT", "LIKE", "LIMIT", "NOT", "NULL", "NULLS", "OFFSET", "ON", "OR", "ORDER", "OUTER",
        "OVER", "PARTITION", "PRECEDING", "QUALIFY", "RANGE", "RECURSIVE", "RETURNING", "RIGHT",
        "ROW", "ROWS", "SELECT", "SET", "SOME", "THEN", "TRUE", "UNBOUNDED", "UNION", "UNKNOWN",
        "UPDATE", "USING", "VALUES", "WHEN", "WHERE", "WINDOW", "WITH"
    };

    private static readonly string[] Operators =
    [
        "!~~*", "!~~", "~~*", "<=>", "->>", "#>>", "!~*", "::", ":=", "=>", ">=", "<=",
        "<>", "!=", "||", "&&", "->", "#>", "#-", "@>", "<@", "@?", "@@", "?|", "?&",
        "~*", "!~", "~~", "<<", ">>", "=="
    ];

    public static List<string> Read(string sql, string profile, IReadOnlyList<ParameterSpec> layout,
        bool anonymousPlaceholders = false)
    {
        var result = new List<string>();
        int occurrence = 0;
        ReadPart(sql, profile, layout, anonymousPlaceholders, result, ref occurrence);
        if (occurrence != layout.Count) throw new InvalidDataException("SQL omits a physical occurrence.");
        return result;
    }

    private static void ReadPart(string sql, string profile, IReadOnlyList<ParameterSpec> layout,
        bool anonymousPlaceholders, List<string> result, ref int occurrence)
    {
        bool pg = profile == "postgres-18";
        bool mysql = profile is "mysql-8.4" or "mariadb-11.8";
        int cursor = 0;
        int lastStringEnd = -1;
        bool lastStringEscapes = false;
        while (cursor < sql.Length)
        {
            int start = cursor;
            char c = sql[cursor++];
            char next = cursor < sql.Length ? sql[cursor] : '\0';
            if (char.IsWhiteSpace(c)) continue;
            if ((c == '-' && next == '-' && (!mysql || cursor + 1 == sql.Length || (char.IsWhiteSpace(sql[cursor + 1]) || char.IsControl(sql[cursor + 1])))) ||
                (mysql && c == '#'))
            {
                while (cursor < sql.Length && sql[cursor] is not ('\r' or '\n')) cursor++;
                continue;
            }
            if (c == '/' && next == '*')
            {
                cursor++;
                int content = cursor;
                int depth = 1;
                while (depth > 0 && cursor < sql.Length)
                {
                    if (sql.AsSpan(cursor).StartsWith("*/")) { depth--; cursor += 2; }
                    else if (pg && sql.AsSpan(cursor).StartsWith("/*")) { depth++; cursor += 2; }
                    else cursor++;
                }
                if (depth != 0) throw new InvalidDataException("SQL comment is unterminated.");
                if (mysql)
                {
                    int end = cursor - 2;
                    if (content < end && sql[content] == '+')
                        result.Add(sql[start..cursor]); // Optimizer hints have their own grammar.
                    else if ((content < end && sql[content] == '!') ||
                             (profile == "mariadb-11.8" && sql.AsSpan(content, end - content).StartsWith("M!", StringComparison.Ordinal)))
                    {
                        int body = content + (sql[content] == 'M' ? 2 : 1);
                        while (body < end && char.IsAsciiDigit(sql[body])) body++;
                        // Preserve the dialect and version qualifier. Only tokenize the SQL inside it.
                        result.Add("directive:" + sql[content..body]);
                        ReadPart(sql[body..end], profile, layout, anonymousPlaceholders, result, ref occurrence);
                        result.Add("end-directive");
                    }
                }
                continue;
            }
            if (c is '\'' or '"' or '`' || (c == '[' && profile == "sqlite-3.45"))
            {
                char end = c == '[' ? ']' : c;
                bool pgString = pg && c == '\'';
                bool continued = pgString && lastStringEnd >= 0 &&
                    ContinuesPostgresString(sql.AsSpan(lastStringEnd, start - lastStringEnd));
                bool escapes = continued ? lastStringEscapes :
                    pgString && start >= 1 && sql[start - 1] is 'E' or 'e' && (start < 2 || !WordPart(sql[start - 2]));
                bool closed = false;
                while (cursor < sql.Length)
                {
                    char ch = sql[cursor++];
                    if (escapes && ch == '\\' && cursor < sql.Length) { cursor++; continue; }
                    if (ch != end) continue;
                    if (end != ']' && cursor < sql.Length && sql[cursor] == end) { cursor++; continue; }
                    closed = true;
                    break;
                }
                if (!closed) throw new InvalidDataException("SQL quoted token is unterminated.");
                if (pgString)
                {
                    if (continued) result.Add("postgres:string-continuation");
                    lastStringEnd = cursor;
                    lastStringEscapes = escapes;
                }
                result.Add(sql[start..cursor]);
                continue;
            }
            if (pg && c == '$' && (next == '$' || Letter(next)))
            {
                int tagEnd = cursor;
                while (tagEnd < sql.Length && (Letter(sql[tagEnd]) || char.IsAsciiDigit(sql[tagEnd]))) tagEnd++;
                if (tagEnd < sql.Length && sql[tagEnd] == '$')
                {
                    var tag = sql[start..(tagEnd + 1)];
                    int close = sql.IndexOf(tag, tagEnd + 1, StringComparison.Ordinal);
                    if (close < 0) throw new InvalidDataException("SQL dollar literal is unterminated.");
                    cursor = close + tag.Length;
                    result.Add(sql[start..cursor]);
                    continue;
                }
            }
            bool numbered = pg && c == '$' && char.IsAsciiDigit(next);
            bool named = !pg && c == '@' && next == 'p' && cursor + 1 < sql.Length && char.IsAsciiDigit(sql[cursor + 1]);
            bool anonymous = anonymousPlaceholders && c == '?' && next is not ('|' or '&');
            if (numbered || named || anonymous)
            {
                int ordinal = occurrence;
                if (!anonymous)
                {
                    if (named) cursor++;
                    int first = cursor;
                    while (cursor < sql.Length && char.IsAsciiDigit(sql[cursor])) cursor++;
                    if (!int.TryParse(sql.AsSpan(first, cursor - first), CultureInfo.InvariantCulture, out ordinal))
                        throw new InvalidDataException("SQL parameter ordinal is invalid.");
                    if (numbered) ordinal--;
                    if (cursor < sql.Length && WordPart(sql[cursor]))
                        throw new InvalidDataException("SQL parameter boundary is invalid.");
                }
                if (occurrence >= layout.Count || ordinal != layout[occurrence].Ordinal)
                    throw new InvalidDataException("SQL placeholder does not match its physical occurrence.");
                result.Add("parameter:" + ordinal.ToString(CultureInfo.InvariantCulture));
                occurrence++;
                continue;
            }
            if (Letter(c))
            {
                while (cursor < sql.Length && WordPart(sql[cursor])) cursor++;
                var word = sql[start..cursor];
                result.Add(Keywords.Contains(word) ? word.ToUpperInvariant() : word);
                continue;
            }
            if (char.IsAsciiDigit(c))
            {
                while (cursor < sql.Length && char.IsAsciiDigit(sql[cursor])) cursor++;
                if (cursor + 1 < sql.Length && sql[cursor] == '.' && char.IsAsciiDigit(sql[cursor + 1]))
                {
                    cursor++;
                    while (cursor < sql.Length && char.IsAsciiDigit(sql[cursor])) cursor++;
                }
                if (cursor < sql.Length && sql[cursor] is 'e' or 'E')
                {
                    int digits = cursor + 1;
                    if (digits < sql.Length && sql[digits] is '+' or '-') digits++;
                    if (digits < sql.Length && char.IsAsciiDigit(sql[digits]))
                    {
                        cursor = digits + 1;
                        while (cursor < sql.Length && char.IsAsciiDigit(sql[cursor])) cursor++;
                    }
                }
                result.Add(sql[start..cursor]);
                continue;
            }
            foreach (var op in Operators)
            {
                if (!sql.AsSpan(start).StartsWith(op, StringComparison.Ordinal)) continue;
                cursor = start + op.Length;
                break;
            }
            result.Add(sql[start..cursor]);
        }
    }

    // PostgreSQL joins successive quoted strings only across whitespace containing a newline.
    // A line comment may contribute its terminator, while a block comment ends the literal.
    private static bool ContinuesPostgresString(ReadOnlySpan<char> gap)
    {
        bool newline = false;
        for (int i = 0; i < gap.Length; i++)
        {
            if (gap[i..].StartsWith("--", StringComparison.Ordinal))
            {
                int end = gap[i..].IndexOfAny('\n', '\r');
                if (end < 0) return false;
                i += end;
            }
            if (gap[i] is '\n' or '\r') newline = true;
            else if (gap[i] is not (' ' or '\t' or '\f' or '\v')) return false;
        }
        return newline;
    }

    private static bool Letter(char ch) => ch == '_' || char.IsLetter(ch);
    private static bool WordPart(char ch) => Letter(ch) || char.IsDigit(ch) || ch == '$';
}
