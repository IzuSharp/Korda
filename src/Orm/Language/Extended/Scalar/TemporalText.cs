using System.Globalization;

namespace Korda.Orm;

internal static class TemporalText
{
    internal static DateOnly? Date(string? text)
    {
        if (text is null) return null;
        int split = text.AsSpan().IndexOfAny('T', ' ');
        return ReadDate(split < 0 ? text : text[..split], lenient: true);
    }

    internal static TimeOnly? Time(string? text, bool legacy)
    {
        if (text is null) return null;
        if (!text.Contains(':') && text.Contains('.')) text = text.Replace('.', ':');
        return ReadTime(text, legacy);
    }

    internal static DateTime? Timestamp(string? text, bool legacy)
    {
        if (text is null) return null;
        if (!ReadTimestamp(text, legacy, out var stamp, out var offset)) return null;
        if (offset is not null) throw MissingZone();
        return stamp;
    }

    internal static DateTimeOffset? Zoned(string? text, bool instant)
    {
        if (text is null) return null;
        if (!ReadTimestamp(text, false, out var stamp, out var offset)) return null;
        if (offset is null) throw MissingZone();
        if (!instant && offset != 0) throw Diagnostics.Facet();
        long ticks = stamp.Ticks - offset.Value * TimeSpan.TicksPerSecond;
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
            throw Diagnostics.Facet();
        return new DateTimeOffset(ticks, TimeSpan.Zero);
    }

    private static bool ReadTimestamp(string text, bool legacy, out DateTime stamp, out int? offset)
    {
        stamp = default;
        offset = null;
        if (text.EndsWith(" UTC", StringComparison.Ordinal)) text = text[..^4] + "Z";
        int split = text.AsSpan().IndexOfAny('T', ' ');
        var date = ReadDate(split < 0 ? text : text[..split], legacy);
        if (date is null) return false;
        string clock = split < 0 ? "00:00:00" : text[(split + 1)..];
        int zone = clock.AsSpan().IndexOfAny('+', '-', 'Z');
        if (zone >= 0)
        {
            string suffix = clock[zone..];
            clock = clock[..zone];
            if (suffix == "Z") offset = 0;
            else
            {
                if (suffix[0] is not ('+' or '-')) return false;
                var pieces = suffix[1..].Split(':');
                if (pieces.Length is < 1 or > 3 || pieces.Any(x => x.Length != 2)) return false;
                int h = Component(pieces[0], 2), m = pieces.Length > 1 ? Component(pieces[1], 2) : 0;
                int s = pieces.Length > 2 ? Component(pieces[2], 2) : 0;
                if (h is < 0 or > 18 || m is < 0 or > 59 || s is < 0 or > 59 || h == 18 && (m != 0 || s != 0))
                    return false;
                offset = (suffix[0] == '-' ? -1 : 1) * (h * 3600 + m * 60 + s);
            }
        }
        var time = ReadTime(clock, legacy: false);
        if (time is null) return false;
        stamp = date.Value.ToDateTime(time.Value, DateTimeKind.Unspecified);
        return true;
    }

    private static DateOnly? ReadDate(string text, bool lenient)
    {
        var pieces = text.Split('-');
        if (pieces.Length != 3) return null;
        int year = Component(pieces[0], 4), month = Component(pieces[1], 2), day = Component(pieces[2], 2);
        if (year < 1 || month is < 1 or > 12 || day is < 1 or > 31) return null;
        if (!lenient && day > DateTime.DaysInMonth(year, month)) return null;
        return new DateOnly(year, month, 1).AddDays(day - 1);
    }

    private static TimeOnly? ReadTime(string text, bool legacy)
    {
        var pieces = text.Split(':');
        if (pieces.Length is < 2 or > 3) return null;
        int h = Component(pieces[0], 2), m = Component(pieces[1], 2);
        var seconds = pieces.Length == 3 ? pieces[2] : "00";
        int point = seconds.IndexOf('.');
        int s = Component(point < 0 ? seconds : seconds[..point], 2);
        if (h < 0 || m < 0 || s < 0 || !legacy && (h > 23 || m > 59 || s > 59)) return null;
        int micros = 0;
        if (point >= 0)
        {
            var fraction = seconds.AsSpan(point + 1);
            if (fraction.IsEmpty || !legacy && fraction.Length > 9) return null;
            foreach (char digit in fraction)
                if (!char.IsAsciiDigit(digit)) return null;
            for (int i = 0; i < fraction.Length; i++)
            {
                if (legacy) continue; // java.sql.Time's text conversion discards fractional seconds.
                if (i < 6) micros = micros * 10 + fraction[i] - '0';
                else if (fraction[i] != '0') throw Diagnostics.Facet();
            }
            for (int i = fraction.Length; i < 6; i++) micros *= 10;
        }
        long ticks = ((h * 3600L + m * 60L + s) * TimeSpan.TicksPerSecond + micros * 10L) % TimeSpan.TicksPerDay;
        return new TimeOnly(ticks);
    }

    private static int Component(string text, int digits) =>
        text.Length > 0 && text.Length <= digits && text.All(char.IsAsciiDigit) &&
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var result) ? result : -1;

    private static KordaOrmException MissingZone() =>
        new("KORM-TYPE-001", "TemporalText", "This date-time conversion requires an explicit zone policy.");
}
