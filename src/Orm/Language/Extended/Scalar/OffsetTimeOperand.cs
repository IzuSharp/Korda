namespace Korda.Orm;

internal static class OffsetTimeOperand
{
    internal static SqlOffsetTime Parse(string text)
    {
        if (text is null) throw Diagnostics.Required();
        ReadOnlySpan<char> span = text.AsSpan();
        int position = 0;
        int hour = Pair(span, ref position);
        if (!Take(span, ref position, ':')) throw Invalid();
        int minute = Pair(span, ref position);
        int second = 0;
        int nanos = 0;
        if (Take(span, ref position, ':'))
        {
            second = Pair(span, ref position);
            if (Take(span, ref position, '.'))
            {
                int digits = 0;
                while (position < span.Length && char.IsAsciiDigit(span[position]))
                {
                    if (digits == 9) throw Invalid();
                    nanos = nanos * 10 + span[position++] - '0';
                    digits++;
                }
                if (digits == 0) throw Invalid();
                for (; digits < 9; digits++) nanos *= 10;
            }
        }

        int offset = 0;
        if (!Take(span, ref position, 'Z'))
        {
            int direction;
            if (Take(span, ref position, '+')) direction = 1;
            else if (Take(span, ref position, '-')) direction = -1;
            else throw Invalid();
            int offsetHour = Pair(span, ref position);
            if (!Take(span, ref position, ':')) throw Invalid();
            int offsetMinute = Pair(span, ref position);
            int offsetSecond = Take(span, ref position, ':') ? Pair(span, ref position) : 0;
            if (offsetMinute >= 60 || offsetSecond >= 60) throw Invalid();
            offset = direction * (offsetHour * 3600 + offsetMinute * 60 + offsetSecond);
        }
        if (position != span.Length || minute >= 60 || second >= 60) throw Invalid();
        return new SqlOffsetTime((hour * 3600L + minute * 60L + second) * 1_000_000_000 + nanos, offset);
    }

    private static int Pair(ReadOnlySpan<char> text, ref int position)
    {
        if (position + 2 > text.Length || !char.IsAsciiDigit(text[position]) || !char.IsAsciiDigit(text[position + 1]))
            throw Invalid();
        var result = (text[position] - '0') * 10 + text[position + 1] - '0';
        position += 2;
        return result;
    }

    private static bool Take(ReadOnlySpan<char> text, ref int position, char value)
    {
        if (position == text.Length || text[position] != value) return false;
        position++;
        return true;
    }

    private static KordaOrmException Invalid() =>
        new("KORM-TYPE-001", "OffsetTime", "Expected an invariant clock and a UTC offset.");
}
