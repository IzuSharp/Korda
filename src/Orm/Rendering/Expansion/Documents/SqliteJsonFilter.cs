using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonFilter
{
    internal const string Operators = "'e','v','=','!','p','n','u','k','w','W'";
    internal static bool IsFilter(SqliteJsonSequenceWriter.Step step) => step.Kind is 'e' or 'v' or '=' or '!' or 'p' or 'n' or 'u' or 'k' or 'w' or 'W';

    // Parse just the predicate forms for which the walker can preserve the SQL/JSON
    // truth value. The enclosing filter discards false and unknown alike.
    internal static SqliteJsonSequenceWriter.Step? Parse(string path, ref int position)
    {
        var input = path.AsSpan(position);
        if (!Take(ref input, "?") || !Take(ref input, "(")) return null;
        int groups = 0;
        while (Take(ref input, "(")) groups++;
        bool negative = Take(ref input, "!");
        int operandGroups = 0;
        while (Take(ref input, "(")) operandGroups++;
        SqliteJsonSequenceWriter.Step step;
        if (Take(ref input, "exists"))
        {
            if (!Take(ref input, "(") || !Take(ref input, "@")) return null;
            string member = "$";
            if (Take(ref input, "."))
            {
                var token = Member(ref input);
                if (token is null || SingleTargetJsonPath.Normalize("$." + token, DatabaseFamily.Sqlite) is not { } normalized)
                    return null;
                member = normalized;
            }
            if (!Take(ref input, ")")) return null;
            step = new(negative ? 'v' : 'e', member);
        }
        else
        {
            if (!Take(ref input, "@") || negative && operandGroups == 0) return null;
            bool type = Take(ref input, ".");
            if (type && (!Take(ref input, "type") || !Take(ref input, "(") || !Take(ref input, ")"))) return null;
            char comparison;
            if (Take(ref input, "==")) comparison = '=';
            else if (Take(ref input, "!=") || Take(ref input, "<>")) comparison = '!';
            else return null;
            if (type)
            {
                if (StringToken(ref input) is not { } literal || StringValue(literal) is not { } name) return null;
                bool equal = comparison == '=';
                step = new(equal != negative ? '=' : '!', name);
            }
            else
            {
                // JSON null and Boolean literal tokens are case-sensitive.
                var value = Take(ref input, "null", StringComparison.Ordinal) ? "null" :
                    Take(ref input, "true", StringComparison.Ordinal) ? "true" :
                    Take(ref input, "false", StringComparison.Ordinal) ? "false" : null;
                if (value is null) return null;
                step = new(negative ? 'n' : 'p', comparison + value);
            }
        }
        int remaining = groups + operandGroups;
        while (remaining > 0 && Take(ref input, ")")) remaining--;
        if (Take(ref input, "is"))
        {
            // "(!P) is unknown" keeps unknown. "!(P is unknown)" keeps the
            // two known states. A bare negated predicate cannot take this suffix.
            if ((negative && remaining == groups) || remaining == groups + operandGroups || input.IsEmpty ||
                input[0] is not (' ' or '\t' or '\r' or '\n') || !Take(ref input, "unknown")) return null;
            bool known = negative && remaining > groups;
            step = step.Kind switch
            {
                'e' or 'v' => new(known ? 'W' : 'w', step.Path),
                'p' or 'n' => new(known ? 'k' : 'u', step.Path),
                _ => new(known ? 'W' : 'w', "$") // Item-type comparisons are always known.
            };
        }
        for (int i = 0; i <= remaining; i++)
            if (!Take(ref input, ")")) return null;
        position = path.Length - input.Length;
        return step;
    }

    private static string? Member(ref ReadOnlySpan<char> input)
    {
        input = SqliteJsonSubscripts.TrimStart(input);
        if (!input.IsEmpty && input[0] == '"')
        {
            var token = StringToken(ref input);
            return token is not null && StringValue(token) is not null ? token : null;
        }
        if (input.IsEmpty || !(char.IsAsciiLetter(input[0]) || input[0] == '_')) return null;
        int length = 1;
        while (length < input.Length && (char.IsAsciiLetterOrDigit(input[length]) || input[length] == '_')) length++;
        string result = input[..length].ToString();
        input = input[length..];
        return result;
    }

    private static string? StringToken(ref ReadOnlySpan<char> input)
    {
        input = SqliteJsonSubscripts.TrimStart(input);
        if (input.IsEmpty || input[0] != '"') return null;
        for (int i = 1; i < input.Length; i++)
        {
            if (input[i] == '\\') i++;
            else if (input[i] == '"')
            {
                string token = input[..(i + 1)].ToString();
                input = input[(i + 1)..];
                return token;
            }
        }
        return null;
    }

    private static string? StringValue(string token)
    {
        try
        {
            using var json = JsonDocument.Parse(token);
            string value = json.RootElement.GetString()!;
            return value.Contains('\0') ? null : value;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private static bool Take(ref ReadOnlySpan<char> input, string token, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        var trimmed = SqliteJsonSubscripts.TrimStart(input);
        if (!trimmed.StartsWith(token, comparison)) return false;
        input = trimmed[token.Length..];
        return true;
    }

    internal static string Rows(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool strict, bool checkedItems)
    {
        if (!steps.Any(IsFilter)) return "";
        const string element = "CASE WHEN json_type(w.item)='array' THEN w.item -> CAST(a.key AS INTEGER) ELSE w.item END";
        string item = strict ? "w.item" : element;
        string attached = strict ? "" :
            " JOIN json_each(CASE WHEN json_type(w.item)='array' THEN w.item ELSE '[0]' END) a";
        string order = strict ? "w.ord" : "w.ord||printf('%010d',a.key)";
        string exists = "json_type(" + item + ",s.p) IS NOT NULL";
        if (!strict)
            exists = "CASE WHEN s.p='$' THEN 1 WHEN json_type(" + item + ")='array' THEN EXISTS " +
                "(SELECT 1 FROM json_each(" + item + ") child WHERE json_type((" + item +
                ") -> CAST(child.key AS INTEGER),s.p) IS NOT NULL) ELSE " + exists + " END";
        // In strict mode a missing member produces unknown. Negating unknown
        // still cannot select an item. A valid member or the current item exists.
        string membership = strict ? "s.op='e' AND " + exists : "(s.op='e') = (" + exists + ")";
        string type = SqliteJsonSequenceWriter.TypeName(item);
        string unknownMember = strict ? "json_type(" + item + ",s.p) IS NULL" : "0";
        string comparison = steps.Any(step => step.Kind is 'p' or 'n' or 'u' or 'k')
            ? "WHEN s.op IN ('p','n','u','k') THEN CASE " + SqliteJsonFilterComparison.State(item, strict) +
                " WHEN 2 THEN s.op IN ('p','k') WHEN 1 THEN s.op='u' ELSE s.op IN ('n','k') END"
            : "";
        return $$"""
            UNION ALL
            SELECT w.i + 1,{{item}},{{order}}{{(checkedItems ? ",0" : "")}}
            FROM walk w JOIN steps s ON s.i=w.i{{attached}}
            WHERE w.item IS NOT NULL AND s.op IN ({{Operators}}) AND CASE
              WHEN s.op IN ('e','v') THEN {{membership}}
              WHEN s.op IN ('w','W') THEN (s.op='w')=({{unknownMember}})
              {{comparison}}
              ELSE (s.op='=') = (({{type}})=s.p COLLATE BINARY) END
            """;
    }
}
