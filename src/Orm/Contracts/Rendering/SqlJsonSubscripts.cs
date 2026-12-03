using System.Globalization;

namespace Korda.Orm;

internal static class SqlJsonSubscripts
{
    internal readonly record struct Bound(bool FromLast, int Offset);
    internal readonly record struct Range(Bound First, Bound Last);

    internal static List<Range>? Parse(ReadOnlySpan<char> source)
    {
        var ranges = new List<Range>();
        do
        {
            if (!ReadBound(ref source, out var first)) return null;
            var last = first;
            var token = TrimStart(source);
            if (token.Length < source.Length && token.StartsWith("to", StringComparison.OrdinalIgnoreCase))
            {
                source = token[2..];
                if (!source.IsEmpty && source[0] is not (' ' or '\t' or '\r' or '\n' or '+' or '-')) return null;
                source = TrimStart(source);
                if (!ReadBound(ref source, out last)) return null;
            }
            else source = token;
            source = TrimStart(source);
            ranges.Add(new(first, last));
            if (source.IsEmpty) return ranges;
            if (source[0] != ',') return null;
            source = source[1..];
        } while (!source.IsEmpty);
        return null;
    }

    internal static ReadOnlySpan<char> TrimStart(ReadOnlySpan<char> value) => value.TrimStart(" \t\r\n".AsSpan());

    internal static bool IsRelativeIndex(ReadOnlySpan<char> text) =>
        ReadBound(ref text, out var bound) && bound.FromLast && TrimStart(text).IsEmpty;

    internal static bool IsSingleRange(ReadOnlySpan<char> source)
    {
        if (!ReadBound(ref source, out _)) return false;
        var separator = TrimStart(source);
        if (separator.Length == source.Length || !separator.StartsWith("to", StringComparison.OrdinalIgnoreCase) ||
            separator.Length < 4 || separator[2] is not (' ' or '\t' or '\r' or '\n' or '+' or '-')) return false;
        source = separator[2..];
        return ReadBound(ref source, out _) && TrimStart(source).IsEmpty;
    }

    private static bool ReadBound(ref ReadOnlySpan<char> source, out Bound bound)
    {
        source = TrimStart(source);
        bool relative = source.StartsWith("last", StringComparison.OrdinalIgnoreCase);
        bound = new(relative, 0);
        if (relative)
        {
            source = source[4..];
            var signToken = TrimStart(source);
            if (signToken.IsEmpty || signToken[0] != '-') return true;
            source = signToken;
        }
        int sign = 1;
        if (!source.IsEmpty && source[0] is '+' or '-')
        {
            sign = source[0] == '-' ? -1 : 1;
            source = TrimStart(source[1..]);
        }
        int count = 0;
        while (count < source.Length && char.IsAsciiDigit(source[count])) count++;
        if (count == 0 || (count > 1 && source[0] == '0') ||
            !int.TryParse(source[..count], NumberStyles.None, CultureInfo.InvariantCulture, out int value)) return false;
        source = source[count..];
        bound = new(relative, sign * value);
        return true;
    }
}
