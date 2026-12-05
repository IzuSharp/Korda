using System.Globalization;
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
            string? member = null;
            bool type = false;
            if (Take(ref input, "."))
            {
                var token = Member(ref input);
                if (token is null) return null;
                type = token.Equals("type", StringComparison.OrdinalIgnoreCase) && Take(ref input, "(");
                if (type)
                {
                    if (!Take(ref input, ")")) return null;
                }
                else if ((member = SingleTargetJsonPath.Normalize("$." + token, DatabaseFamily.Sqlite)) is null)
                    return null;
            }
            if (!type && Take(ref input, "like_regex"))
            {
                if (StringToken(ref input) is not { } expression || StringValue(expression) is not { } pattern) return null;
                string flags = "";
                if (Take(ref input, "flag"))
                {
                    if (StringToken(ref input) is not { } token || StringValue(token) is not { } value) return null;
                    flags = value;
                }
                if (SqliteJsonRegex.Parse(pattern, flags) is not { } match) return null;
                step = new(negative ? 'n' : 'p', match, FilterMember: member);
            }
            else
            {
                char comparison;
                if (Take(ref input, "==")) comparison = '=';
                else if (Take(ref input, "!=") || Take(ref input, "<>")) comparison = '!';
                else if (!type && Take(ref input, "<=")) comparison = 'L';
                else if (!type && Take(ref input, ">=")) comparison = 'G';
                else if (!type && Take(ref input, "<")) comparison = '<';
                else if (!type && Take(ref input, ">")) comparison = '>';
                else return null;
                if (type)
                {
                    if (StringToken(ref input) is not { } literal || StringValue(literal) is not { } name) return null;
                    bool equal = comparison == '=';
                    step = new(equal != negative ? '=' : '!', name);
                }
                else
                {
                    var value = CompareLiteral(ref input, comparison);
                    if (value is null) return null;
                    step = new(negative ? 'n' : 'p', comparison + value, FilterMember: member);
                }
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
                'p' or 'n' => step with { Kind = known ? 'k' : 'u' },
                _ => new(known ? 'W' : 'w', "$") // Item-type comparisons are always known.
            };
        }
        for (int i = 0; i <= remaining; i++)
            if (!Take(ref input, ")")) return null;
        position = path.Length - input.Length;
        return step;
    }

    private static string? CompareLiteral(ref ReadOnlySpan<char> input, char comparison)
    {
        input = SqlJsonSubscripts.TrimStart(input);
        if (input.IsEmpty) return null;
        if (input[0] == '"')
        {
            var token = StringToken(ref input);
            return token is not null && StringValue(token) is not null ? token : null;
        }
        if (char.IsAsciiDigit(input[0]) || input[0] == '-')
        {
            int length = 0;
            while (length < input.Length && (char.IsAsciiDigit(input[length]) || input[length] is '.' or '+' or '-' or 'e' or 'E')) length++;
            var token = input[..length];
            if (!FiniteJsonNumber(token)) return null;
            input = input[length..];
            return token.ToString();
        }
        // JSON null and Boolean literal tokens are case-sensitive.
        if (comparison is not ('=' or '!')) return null;
        if (Take(ref input, "null", StringComparison.Ordinal)) return "null";
        if (Take(ref input, "true", StringComparison.Ordinal)) return "true";
        return Take(ref input, "false", StringComparison.Ordinal) ? "false" : null;
    }

    private static bool FiniteJsonNumber(ReadOnlySpan<char> token)
    {
        try
        {
            using var json = JsonDocument.Parse(token.ToString());
            if (json.RootElement.ValueKind != JsonValueKind.Number) return false;
        }
        catch (JsonException) { return false; }
        int marker = token.IndexOfAny('e', 'E');
        int exponent = 0;
        if (marker >= 0 && !int.TryParse(token[(marker + 1)..], NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out exponent)) return false;
        var mantissa = marker < 0 ? token : token[..marker];
        if (mantissa[0] == '-') mantissa = mantissa[1..];
        int dot = mantissa.IndexOf('.');
        int fraction = dot < 0 ? 0 : mantissa.Length - dot - 1;
        int digits = 0;
        foreach (char digit in mantissa)
            if (digit != '.' && (digits != 0 || digit != '0')) digits++;
        return exponent >= fraction - 16383 && exponent <= 1073741823 &&
            (digits == 0 || (long)digits + exponent - fraction <= 131072);
    }

    private static string? Member(ref ReadOnlySpan<char> input)
    {
        input = SqlJsonSubscripts.TrimStart(input);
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
        input = SqlJsonSubscripts.TrimStart(input);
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
        var trimmed = SqlJsonSubscripts.TrimStart(input);
        if (!trimmed.StartsWith(token, comparison)) return false;
        input = trimmed[token.Length..];
        return true;
    }

    private static bool IsBooleanOrNull(SqliteJsonSequenceWriter.Step step) => step.Path[1] is 't' or 'f' or 'n';

    private static string KeepComparison(string state) => "CASE " + state +
        " WHEN 2 THEN s.op IN ('p','k') WHEN 1 THEN s.op='u' ELSE s.op IN ('n','k') END";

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
        var valueComparisons = steps.Where(step => step.Kind is 'p' or 'n' or 'u' or 'k').ToArray();
        var regex = valueComparisons.Where(step => SqliteJsonRegex.IsMatch(step.Path)).ToArray();
        valueComparisons = valueComparisons.Where(step => !SqliteJsonRegex.IsMatch(step.Path)).ToArray();
        var direct = valueComparisons.Where(step => step.FilterMember is null).ToArray();
        bool ordered = direct.Any(step => !IsBooleanOrNull(step));
        bool simple = direct.Any(IsBooleanOrNull);
        var predicates = new List<(string Guard, string Condition)>();
        if (steps.Any(step => step.Kind is 'e' or 'v'))
            predicates.Add(("s.op IN ('e','v')", membership));
        if (steps.Any(step => step.Kind is 'w' or 'W'))
            predicates.Add(("s.op IN ('w','W')", "(s.op='w')=(" + unknownMember + ")"));
        const string compare = "s.op IN ('p','n','u','k')";
        static bool NumericLiteral(SqliteJsonSequenceWriter.Step step) =>
            step.Path[1] == '-' || char.IsAsciiDigit(step.Path[1]);
        if (regex.Length > 0)
        {
            const string pattern = compare + " AND substr(s.p,1,1) IN ('^','$','#','~')";
            bool withMember = regex.Any(step => step.FilterMember is not null);
            bool withoutMember = regex.Any(step => step.FilterMember is null);
            if (withMember)
                predicates.Add((pattern + (withoutMember ? " AND s.member_path IS NOT NULL" : ""),
                    KeepComparison(SqliteJsonRegex.State(item, strict, member: true))));
            if (withoutMember)
                predicates.Add((pattern, KeepComparison(SqliteJsonRegex.State(item, strict, member: false))));
        }
        if (direct.Length != valueComparisons.Length)
        {
            string guard = direct.Length == 0 ? "" : " AND s.member_path IS NOT NULL";
            bool numeric = valueComparisons.Where(step => step.FilterMember is not null).All(NumericLiteral);
            predicates.Add((compare + guard, KeepComparison(SqliteJsonOrderedComparison.State(item, strict, numeric, member: true))));
        }
        if (simple)
        {
            string guard = ordered ? " AND substr(s.p,2,1) IN ('n','t','f')" : "";
            predicates.Add((compare + guard, KeepComparison(SqliteJsonFilterComparison.State(item, strict))));
        }
        if (ordered)
        {
            bool numeric = direct.Where(step => !IsBooleanOrNull(step)).All(NumericLiteral);
            predicates.Add((compare, KeepComparison(SqliteJsonOrderedComparison.State(item, strict, numeric))));
        }
        if (steps.Any(step => step.Kind is '=' or '!'))
            predicates.Add(("s.op IN ('=','!')", "(s.op='=')=((" + type + ")=s.p COLLATE BINARY)"));
        // The path fixes which filter operations this walk can encounter. Avoid
        // adding unreachable subqueries to SQLite 3.45's bounded parser stack.
        string predicate = predicates.Count == 1 ? predicates[0].Condition :
            "CASE " + string.Join(" ", predicates.Select(p => $"WHEN {p.Guard} THEN {p.Condition}")) + " END";
        return $$"""
            UNION ALL
            SELECT w.i + 1,{{item}},{{order}}{{(checkedItems ? ",0" : "")}}
            FROM walk w JOIN steps s ON s.i=w.i{{attached}}
            WHERE w.item IS NOT NULL AND s.op IN ({{Operators}}) AND {{predicate}}
            """;
    }
}
