using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonBoundInstant
{
    // Sending a JSON document needs no UTC transport conversion. A finite result
    // can exceed that codec's range and is checked when the projection is read.
    internal static bool Supports(string text, int precision)
    {
        if (text.Equals("epoch", StringComparison.OrdinalIgnoreCase)) return true;
        if (text.Length is < 20 or > 32 || text[4] != '-' || text[7] != '-' ||
            text[10] is not ('T' or ' ') || text[13] != ':' || text[16] != ':' ||
            !Digits(text.AsSpan(0,4), out int year) || year < 1000 ||
            !Digits(text.AsSpan(5,2), out int month) || !Digits(text.AsSpan(8,2), out int day) ||
            !Digits(text.AsSpan(11,2), out int hour) || hour > 23 ||
            !Digits(text.AsSpan(14,2), out int minute) || minute > 59 ||
            !Digits(text.AsSpan(17,2), out int second) || second > 59) return false;
        var suffix = text.AsSpan(19);
        int micros = 0;
        if (suffix[0] == '.')
        {
            int end = suffix.IndexOfAny("Zz+-");
            if (end is < 2 or > 7 || !Digits(suffix[1..end], out micros)) return false;
            for (int i = end; i < 7; i++) micros *= 10;
            suffix = suffix[end..];
        }
        int offset = 0;
        if (!suffix.Equals("Z", StringComparison.OrdinalIgnoreCase))
        {
            if (suffix.Length is not (3 or 5 or 6) || suffix[0] is not ('+' or '-') ||
                !Digits(suffix.Slice(1,2), out int hours) || hours > 15) return false;
            int minutes = 0;
            if (suffix.Length > 3 && (suffix.Length == 6 && suffix[3] != ':' ||
                    !Digits(suffix[^2..], out minutes) || minutes > 59)) return false;
            offset = (hours * 60 + minutes) * (suffix[0] == '-' ? -1 : 1);
        }
        // Bad calendars inside this grammar are ordinary SQL conversion errors.
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return true;
        long ticks = new DateTime(year, month, day, hour, minute, second).Ticks + micros * TimeSpan.TicksPerMicrosecond;
        long minimum = new DateTime(1000, 1, 1).Ticks;
        long maximum = new DateTime(9999, 12, 31, 23, 59, 59, 499, 999).Ticks;
        if (ticks > maximum) return false;
        ticks -= offset * TimeSpan.TicksPerMinute;
        long scale = TimeSpan.TicksPerMicrosecond;
        for (int places = precision; places < 6; places++) scale *= 10;
        long rounded = (ticks + scale / 2 - (ticks < new DateTime(2000, 1, 1).Ticks ? 1 : 0)) / scale * scale;
        return ticks >= minimum && ticks <= maximum && rounded >= minimum && rounded <= maximum;
    }

    private static bool Digits(ReadOnlySpan<char> value, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
        !value.ContainsAnyExceptInRange('0', '9');
}
