using System.Globalization;

namespace Korda.Orm;

internal static class MySqlJsonBoundInstant
{
    // Sending a JSON document needs no UTC transport conversion. A finite result
    // can exceed that codec's range and is checked when the projection is read.
    internal static bool Supports(string text, int precision)
    {
        if (text.Equals("epoch", StringComparison.OrdinalIgnoreCase)) return true;
        if (text.Length is < 20 or > 35 || text[4] != '-' || text[7] != '-' ||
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
        if (!TryOffsetSeconds(suffix, out int? offset)) return false;
        // Bad calendars and offset components in this grammar take SQL/JSON ON ERROR.
        if (offset is null || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return true;
        long ticks = new DateTime(year, month, day, hour, minute, second).Ticks + micros * TimeSpan.TicksPerMicrosecond;
        long minimum = new DateTime(1000, 1, 1).Ticks;
        long maximum = new DateTime(9999, 12, 31, 23, 59, 59, 499, 999).Ticks;
        if (ticks > maximum) return false;
        ticks -= offset.Value * TimeSpan.TicksPerSecond;
        long scale = TimeSpan.TicksPerMicrosecond;
        for (int places = precision; places < 6; places++) scale *= 10;
        long rounded = (ticks + scale / 2 - (ticks < new DateTime(2000, 1, 1).Ticks ? 1 : 0)) / scale * scale;
        return ticks >= minimum && ticks <= maximum && rounded >= minimum && rounded <= maximum;
    }

    private static bool TryOffsetSeconds(ReadOnlySpan<char> suffix, out int? offset)
    {
        offset = 0;
        if (suffix.Equals("Z", StringComparison.OrdinalIgnoreCase)) return true;
        if (suffix.Length is not (3 or 5 or 6 or 7 or 9) || suffix[0] is not ('+' or '-') ||
            suffix.Length is 6 or 9 && suffix[3] != ':' || suffix.Length == 9 && suffix[6] != ':') return false;
        // Without colons, PostgreSQL assigns the last two digits to minutes, even in +000042.
        int hourDigits = suffix.Length == 7 ? 4 : 2;
        int minutes = 0, seconds = 0;
        if (!Digits(suffix.Slice(1, hourDigits), out int hours) ||
            suffix.Length > 3 && !Digits(suffix.Slice(suffix.Length is 6 or 9 ? 4 : 1 + hourDigits, 2), out minutes) ||
            suffix.Length == 9 && !Digits(suffix[^2..], out seconds)) return false;
        offset = hours <= 15 && minutes <= 59 && seconds <= 59
            ? (hours * 3600 + minutes * 60 + seconds) * (suffix[0] == '-' ? -1 : 1) : null;
        return true;
    }

    private static bool Digits(ReadOnlySpan<char> value, out int number) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out number) &&
        !value.ContainsAnyExceptInRange('0', '9');
}
