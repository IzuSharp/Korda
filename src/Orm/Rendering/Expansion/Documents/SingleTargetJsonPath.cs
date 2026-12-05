using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

// Normalize fixed member names and array subscripts. Preserve quoted member tokens
// on MySQL/MariaDB and express a relative subscript in the engine's path dialect.
internal static class SingleTargetJsonPath
{
    internal static string? Normalize(string path, DatabaseFamily family)
    {
        bool sqlite = family == DatabaseFamily.Sqlite;
        if (path.Length == 0 || path[0] != '$') return null;
        StringBuilder? normalized = null;
        int copied = 0;
        int i = 1;
        while (i < path.Length)
        {
            if (path[i] == '.')
            {
                i++;
                if (i < path.Length && path[i] == '"')
                {
                    int start = i++;
                    while (i < path.Length && path[i] != '"')
                    {
                        if (path[i] == '\\') i++;
                        i++;
                    }
                    if (i >= path.Length) return null;
                    i++;
                    try
                    {
                        using var member = JsonDocument.Parse(path.AsMemory(start, i - start));
                        string name = member.RootElement.GetString()!;
                        if (sqlite)
                        {
                            // SQLite 3.45 closes a quoted member at an escaped double quote.
                            normalized ??= new StringBuilder(path.Length);
                            normalized.Append(path, copied, start - copied).Append('"')
                                .Append(JsonEncodedText.Encode(name).ToString()).Append('"');
                            copied = i;
                        }
                    }
                    catch (Exception error) when (error is JsonException or InvalidOperationException or ArgumentException)
                    {
                        return null;
                    }
                    continue;
                }
                if (sqlite)
                {
                    if (!SqliteMemberIndexPath.ReadName(path.AsSpan(), ref i)) return null;
                    continue;
                }
                if (i == path.Length || !(char.IsAsciiLetter(path[i]) || path[i] == '_')) return null;
                i++;
                while (i < path.Length && (char.IsAsciiLetterOrDigit(path[i]) || path[i] == '_')) i++;
            }
            else
            {
                if (path[i++] != '[') return null;
                int content = i;
                SkipWhitespace(path, ref i);
                int index = 0;
                bool relative = path.AsSpan(i).StartsWith("last", StringComparison.Ordinal);
                if (relative)
                {
                    i += 4;
                    SkipWhitespace(path, ref i);
                    if (i < path.Length && path[i] == '-')
                    {
                        i++;
                        SkipWhitespace(path, ref i);
                        if (!Index(path, ref i, out index) || (sqlite && index == int.MaxValue)) return null;
                    }
                }
                else if (!Index(path, ref i, out index)) return null;
                SkipWhitespace(path, ref i);
                if (i >= path.Length || path[i] != ']') return null;
                if (relative || !char.IsAsciiDigit(path[content]) || !char.IsAsciiDigit(path[i - 1]))
                {
                    normalized ??= new StringBuilder(path.Length);
                    normalized.Append(path, copied, content - copied);
                    if (relative && sqlite)
                        normalized.Append("#-").Append((index + 1).ToString(CultureInfo.InvariantCulture));
                    else if (relative)
                    {
                        // MariaDB JSON_TABLE rejects the spaces in SQL/JSON's [last - n].
                        normalized.Append("last");
                        if (index != 0) normalized.Append('-').Append(index.ToString(CultureInfo.InvariantCulture));
                    }
                    else normalized.Append(index.ToString(CultureInfo.InvariantCulture));
                    copied = i;
                }
                i++;
            }
        }
        return normalized is null ? path : normalized.Append(path, copied, path.Length - copied).ToString();
    }

    private static bool Index(string path, ref int position, out int index)
    {
        int start = position;
        while (position < path.Length && char.IsAsciiDigit(path[position])) position++;
        index = 0;
        return start < position && (position == start + 1 || path[start] != '0') &&
            int.TryParse(path.AsSpan(start, position - start), NumberStyles.None, CultureInfo.InvariantCulture, out index);
    }

    private static void SkipWhitespace(string path, ref int position)
    {
        while (position < path.Length && path[position] is ' ' or '\t' or '\r' or '\n') position++;
    }
}
