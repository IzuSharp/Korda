using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonFilter
{
    internal const string Operators = "'e','v','=','!'";
    internal static bool IsFilter(SqliteJsonSequenceWriter.Step step) => step.Kind is 'e' or 'v' or '=' or '!';

    // Parse just the predicate forms for which the walker can preserve the SQL/JSON
    // truth value. The enclosing filter discards false and unknown alike.
    internal static SqliteJsonSequenceWriter.Step? Parse(string path, ref int position)
    {
        var input = path.AsSpan(position);
        if (!Take(ref input, "?") || !Take(ref input, "(")) return null;
        int groups = 0;
        while (Take(ref input, "(")) groups++;
        bool negative = Take(ref input, "!");
        while (Take(ref input, "(")) groups++;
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
            if (negative || !Take(ref input, "@") || !Take(ref input, ".") || !Take(ref input, "type") ||
                !Take(ref input, "(") || !Take(ref input, ")")) return null;
            char comparison;
            if (Take(ref input, "==")) comparison = '=';
            else if (Take(ref input, "!=") || Take(ref input, "<>")) comparison = '!';
            else return null;
            if (StringToken(ref input) is not { } literal || StringValue(literal) is not { } type) return null;
            step = new(comparison, type);
        }
        for (int i = 0; i <= groups; i++)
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

    private static bool Take(ref ReadOnlySpan<char> input, string token)
    {
        var trimmed = SqliteJsonSubscripts.TrimStart(input);
        if (!trimmed.StartsWith(token, StringComparison.OrdinalIgnoreCase)) return false;
        input = trimmed[token.Length..];
        return true;
    }

    internal static string Rows(bool strict, bool checkedItems)
    {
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
        return $$"""
            UNION ALL
            SELECT w.i + 1,{{item}},{{order}}{{(checkedItems ? ",0" : "")}}
            FROM walk w JOIN steps s ON s.i=w.i{{attached}}
            WHERE w.item IS NOT NULL AND s.op IN ({{Operators}}) AND CASE
              WHEN s.op IN ('e','v') THEN {{membership}}
              ELSE (s.op='=') = (({{type}})=s.p COLLATE BINARY) END
            """;
    }
}
