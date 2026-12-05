using System.Globalization;

namespace Korda.Orm;

internal static class SqlJsonTemporalContext
{
    // The caller has selected one JSON string. Containers, JSONB input validation and
    // SQL/JSON path outcomes precede this check. A null result leaves conversion to the caller.
    internal static string? Missing(string text, string kind, bool query)
    {
        if (kind is not ("date" or "time" or "timestamp" or "timestamptz") || text.Length > 64) return null;
        // QUERY passes serialized JSON escapes to the type input function. VALUE decodes the string.
        var value = query ? text.AsSpan().Trim(' ') : text.AsSpan().Trim(" \t\r\n");
        if (value.Equals("now", StringComparison.OrdinalIgnoreCase) ||
            kind != "time" && (value.Equals("today", StringComparison.OrdinalIgnoreCase) ||
                               value.Equals("yesterday", StringComparison.OrdinalIgnoreCase) ||
                               value.Equals("tomorrow", StringComparison.OrdinalIgnoreCase)))
            return "temporal-transaction-start";

        int space = value.IndexOf(' ');
        var day = space < 0 ? value : value[..space];
        var clock = space < 0 ? default : value[(space + 1)..];
        bool offset = false;
        if ((space < 0 && kind != "time" || space >= 0 && Clock(clock, out offset)) &&
            SlashDate(day, out var mdy, out var dmy, out var ymd))
        {
            if (mdy is null && dmy is null && ymd is null) return null;
            bool order = kind == "time" ? mdy is null || dmy is null || ymd is null : mdy != dmy || mdy != ymd;
            if (order) return "temporal-date-order";
            if (kind == "timestamptz" && !offset) return "temporal-session-zone";
            return null;
        }

        if (kind != "timestamptz") return null;
        int zoneStart = value.LastIndexOf(' ');
        if (zoneStart >= 0 && (value[(zoneStart + 1)..].Equals("America/New_York", StringComparison.OrdinalIgnoreCase) ||
                               value[(zoneStart + 1)..].Equals("Europe/Berlin", StringComparison.OrdinalIgnoreCase)))
            return zoneStart > 10 && LocalCalendar(value[..zoneStart]) ? "temporal-zone-rules" : null;
        return LocalCalendar(value) ? "temporal-session-zone" : null;
    }

    private static bool SlashDate(ReadOnlySpan<char> value, out DateOnly? mdy, out DateOnly? dmy, out DateOnly? ymd)
    {
        if (SqliteJsonFrozenTemporal.ShortDates(value, out mdy, out dmy, out ymd)) return true;
        // PostgreSQL YMD treats the leading pair as the year and the trailing four digits as
        // a day. Only MDY and DMY can admit this spelling with a year of at least 1000.
        if (value.Length != 10 || value[2] != '/' || value[5] != '/' || value[6] is < '1' or > '9') return false;
        var culture = CultureInfo.InvariantCulture;
        if (DateOnly.TryParseExact(value, "MM/dd/yyyy", culture, DateTimeStyles.None, out var a)) mdy = a;
        if (DateOnly.TryParseExact(value, "dd/MM/yyyy", culture, DateTimeStyles.None, out var b)) dmy = b;
        return mdy.HasValue || dmy.HasValue;
    }

    private static bool LocalCalendar(ReadOnlySpan<char> value) =>
        value.Length >= 10 && DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out _) && (value.Length == 10 || value[10] is ' ' or 'T' &&
                Clock(value[11..], out bool offset) && !offset);

    private static bool Clock(ReadOnlySpan<char> value, out bool offset)
    {
        offset = false;
        int zone = value.IndexOfAny("+-Zz");
        if (zone >= 0)
        {
            var suffix = value[zone..];
            if (!suffix.Equals("Z", StringComparison.OrdinalIgnoreCase))
            {
                if (suffix[0] is not ('+' or '-')) return false;
                var digits = suffix[1..];
                if (digits.Length is not (2 or 4 or 5) || digits.Length == 5 && digits[2] != ':' ||
                    !int.TryParse(digits[..2], NumberStyles.None, CultureInfo.InvariantCulture, out int h) || h > 15 ||
                    digits.Length > 2 && (!int.TryParse(digits[^2..], NumberStyles.None, CultureInfo.InvariantCulture, out int m) || m > 59))
                    return false;
            }
            offset = true;
            value = value[..zone];
        }
        if (value.Length != 8 && (value.Length is < 10 or > 15 || value[8] != '.')) return false;
        return TimeOnly.TryParseExact(value, value.Length == 8 ? "HH:mm:ss" : "HH:mm:ss.FFFFFF",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }
}
