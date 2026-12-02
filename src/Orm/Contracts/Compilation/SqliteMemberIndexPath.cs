using System.Globalization;

namespace Korda.Orm;

// Validate the bound text before opening a command. The SQL template processes these
// tokens as data and keeps the original text available at every other occurrence.
internal static class SqliteMemberIndexPath
{
    internal static bool Accepts(string path)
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
                if (i == text.Length || !(char.IsAsciiLetter(text[i]) || text[i] == '_')) return false;
                do { i++; } while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'));
                continue;
            }
            if (text[i - 1] != '[') return false;
            int start = i;
            while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
            if (start == i || i == text.Length || text[i++] != ']') return false;
            var index = text[start..(i - 1)];
            if ((index.Length > 1 && index[0] == '0') ||
                !int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out _)) return false;
        }
        return true;
    }
}
