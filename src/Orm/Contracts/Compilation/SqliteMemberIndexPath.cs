using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

// Validate the bound text before opening a command. The SQL template processes these
// tokens as data and keeps the original text available at every other occurrence.
internal static class SqliteMemberIndexPath
{
    internal static bool Accepts(string path, bool allowNullCharacter = true, bool allowArrayWildcard = false, bool allowItemMethods = false, bool allowRelativeIndex = false, bool allowIndexRange = false, bool allowSubscriptList = false)
    {
        var text = path.AsSpan().Trim(" \t\r\n".AsSpan());
        int root = text.IndexOf('$');
        if (root > 0)
        {
            var mode = text[..root].TrimEnd(" \t\r\n".AsSpan());
            if (!mode.Equals("strict", StringComparison.OrdinalIgnoreCase) && !mode.Equals("lax", StringComparison.OrdinalIgnoreCase))
                return false;
            text = text[root..];
        }
        if (text.IsEmpty || text[0] != '$') return false;

        for (int i = 1; i < text.Length;)
        {
            if (text[i++] == '.')
            {
                if (allowItemMethods && ItemMethodLength(text[i..]) is > 0 and var method)
                {
                    i += method;
                    continue;
                }
                if (i < text.Length && text[i] == '"')
                {
                    if (!ReadQuoted(text, ref i, allowNullCharacter)) return false;
                }
                else if (!ReadName(text, ref i)) return false;
                continue;
            }
            if (text[i - 1] != '[') return false;
            if ((allowArrayWildcard || allowRelativeIndex || allowIndexRange || allowSubscriptList) && text[i..].IndexOf(']') is >= 1 and var close)
            {
                var subscript = text.Slice(i, close);
                if ((allowArrayWildcard && subscript.Trim(" \t\r\n".AsSpan()).SequenceEqual("*")) ||
                    (allowRelativeIndex && SqlJsonSubscripts.IsRelativeIndex(subscript)) ||
                    (allowIndexRange && SqlJsonSubscripts.IsSingleRange(subscript)) ||
                    (allowSubscriptList && subscript.Contains(',') && SqlJsonSubscripts.Parse(subscript) is { Count: > 1 }))
                {
                    i += close + 1;
                    continue;
                }
            }
            int start = i;
            while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
            if (start == i || i == text.Length || text[i++] != ']') return false;
            var index = text[start..(i - 1)];
            if ((index.Length > 1 && index[0] == '0') ||
                !int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out _)) return false;
        }
        return true;
    }

    // The path was validated by the occurrence layout or by ResolveTemporalPath. Keep the same
    // member/index grammar and last-key semantics as the physical JSON1 walk.
    internal static List<JsonElement> Select(string path, JsonElement root)
    {
        var input = path.AsSpan().Trim(" \t\r\n".AsSpan());
        int first = input.IndexOf('$');
        bool strict = input[..first].Trim().Equals("strict", StringComparison.OrdinalIgnoreCase);
        input = input[first..];
        List<JsonElement> items = [root];
        for (int i = 1; i < input.Length && items.Count > 0;)
        {
            List<JsonElement> next = [];
            if (input[i++] == '.')
            {
                int start = i;
                string member;
                if (input[i] == '"')
                {
                    ReadQuoted(input, ref i, true);
                    using var name = JsonDocument.Parse(input[start..i].ToString());
                    member = name.RootElement.GetString()!;
                }
                else
                {
                    ReadName(input, ref i);
                    member = input[start..i].ToString();
                }
                foreach (var item in items)
                {
                    if (strict && (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(member, out _)))
                        return []; // A structural error takes the path policy even if another item matched.
                    AddMember(item, member, strict, next);
                }
            }
            else
            {
                int close = input[i..].IndexOf(']');
                var subscript = input.Slice(i, close).Trim(" \t\r\n");
                bool wildcard = subscript.SequenceEqual("*");
                int index = wildcard ? 0 : int.Parse(subscript, CultureInfo.InvariantCulture);
                i += close + 1;
                foreach (var item in items)
                {
                    if (item.ValueKind == JsonValueKind.Array)
                    {
                        if (wildcard) next.AddRange(item.EnumerateArray());
                        else if (index < item.GetArrayLength()) next.Add(item[index]);
                        else if (strict) return [];
                    }
                    else if (strict) return [];
                    else if (wildcard || index == 0) next.Add(item);
                }
            }
            items = next;
        }
        return items;
    }

    internal static List<JsonElement> SelectLaxMember(JsonElement item, string member)
    {
        List<JsonElement> selected = [];
        AddMember(item, member, false, selected);
        return selected;
    }

    private static void AddMember(JsonElement item, string member, bool strict, List<JsonElement> selected)
    {
        if (!strict && item.ValueKind == JsonValueKind.Array)
        {
            foreach (var element in item.EnumerateArray())
                AddObjectMember(element);
        }
        else AddObjectMember(item);

        void AddObjectMember(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(member, out var value)) selected.Add(value);
        }
    }

    private static int ItemMethodLength(ReadOnlySpan<char> text)
    {
        const string whitespace = " \t\r\n";
        var token = text.TrimStart(whitespace.AsSpan());
        if (!token.StartsWith("type", StringComparison.OrdinalIgnoreCase) &&
            !token.StartsWith("size", StringComparison.OrdinalIgnoreCase)) return 0;
        token = token[4..].TrimStart(whitespace.AsSpan());
        if (token.IsEmpty || token[0] != '(') return 0;
        token = token[1..].TrimStart(whitespace.AsSpan());
        return !token.IsEmpty && token[0] == ')' ? text.Length - token.Length + 1 : 0;
    }

    internal static bool ReadName(ReadOnlySpan<char> path, ref int position)
    {
        int start = position;
        while (position < path.Length)
        {
            char c = path[position];
            if (char.IsAscii(c))
            {
                if (!(char.IsAsciiLetter(c) || c == '_' || (position > start && char.IsAsciiDigit(c)))) break;
                position++;
            }
            else
            {
                if (Rune.DecodeFromUtf16(path[position..], out _, out int width) != OperationStatus.Done) return false;
                position += width;
            }
        }
        return position > start;
    }

    private static bool ReadQuoted(ReadOnlySpan<char> path, ref int position, bool allowNullCharacter)
    {
        int start = position++;
        while (position < path.Length)
        {
            char c = path[position++];
            if (c == '\\')
            {
                if (position == path.Length) return false;
                position++;
            }
            else if (c == '"')
            {
                try
                {
                    using var member = JsonDocument.Parse(path[start..position].ToString());
                    string name = member.RootElement.GetString()!;
                    return allowNullCharacter || !name.Contains('\0');
                }
                catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
                {
                    return false;
                }
            }
        }
        return false;
    }
}
