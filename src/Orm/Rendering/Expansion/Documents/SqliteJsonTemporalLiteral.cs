using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonTemporalLiteral
{
    // Normalize fixed data only when the selected clock value is independent of the
    // database or host timezone. Keep its JSON shape and SQL path evaluation intact.
    internal static LiteralNode? Normalize(SqlNode source, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps,
        bool dynamicPath, bool query, string kind)
    {
        if (source is not LiteralNode { Value: TypedLiteral.TextValue original } literal ||
            !SqliteJsonLiteralInput.Proves(source, steps, dynamicPath, value => Canonical(value, kind) is not null, singletonArraysOnly: query))
            return null;
        using var document = JsonDocument.Parse(original.Value);
        var output = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(output)) Write(document.RootElement, kind, writer);
        return literal with { Value = new TypedLiteral.TextValue(Encoding.UTF8.GetString(output.WrittenSpan)) };
    }

    private static string? Canonical(JsonElement item, string kind)
    {
        if (item.ValueKind != JsonValueKind.String) return null;
        string text = item.GetString()!;
        var input = text.AsSpan();
        if (!StripOffset(ref input, out TimeSpan? offset)) return null;

        bool hasDate = input.Length >= 10 && input[4] == '-' && input[7] == '-';
        DateOnly date = default;
        if (hasDate)
        {
            if (!DateOnly.TryParseExact(input[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date)) return null;
            if (input.Length == 10)
            {
                if (offset.HasValue) return null;
                return kind switch { "date" => text, "timestamp" => text + "T00:00:00.000000", _ => null };
            }
            if (input[10] is not ('T' or ' ')) return null;
            // PostgreSQL's time_in accepts a full date only before a space and a colon clock.
            if (kind == "time" && (input[10] != ' ' || !input[11..].Contains(':'))) return null;
            input = input[11..];
        }
        else if (kind != "time") return null;

        // PostgreSQL tokenizes compact HHMM followed by a minus sign as a date field.
        // Even -00:00 follows that lexical rule, despite being arithmetically zero.
        if (offset.HasValue && input.Length == 4 && text.Length >= 6 && text[^6] == '-' &&
            !input.Contains(':')) return null;
        if (LocalClock(input, offset.HasValue) is not { } clock) return null;
        var culture = CultureInfo.InvariantCulture;
        if (kind == "date") return date.ToString("yyyy-MM-dd", culture);
        if (kind == "time") return clock.ToString("HH:mm:ss.ffffff", culture);
        var stamp = date.ToDateTime(clock);
        if (kind == "timestamp") return stamp.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", culture);
        if (offset is null) return null;
        long utcTicks = stamp.Ticks - offset.Value.Ticks;
        return utcTicks < DateTime.MinValue.Ticks || utcTicks > DateTime.MaxValue.Ticks ? null
            : new DateTime(utcTicks, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", culture);
    }

    private static bool StripOffset(ref ReadOnlySpan<char> input, out TimeSpan? offset)
    {
        offset = null;
        if (input.EndsWith("Z", StringComparison.Ordinal))
        {
            input = input[..^1];
            offset = TimeSpan.Zero;
        }
        else if (input.Length >= 6 && input[^3] == ':' && input[^6] is '+' or '-')
        {
            if (!Digits(input.Slice(input.Length - 5, 2), out int hours) || !Digits(input[^2..], out int minutes) ||
                minutes > 59 || hours > 14 || hours == 14 && minutes != 0) return false;
            offset = TimeSpan.FromMinutes((hours * 60 + minutes) * (input[^6] == '+' ? 1 : -1));
            input = input[..^6];
        }
        return true;
    }

    private static TimeOnly? LocalClock(ReadOnlySpan<char> text, bool hasZone)
    {
        bool am = text.EndsWith(" AM", StringComparison.OrdinalIgnoreCase);
        bool pm = text.EndsWith(" PM", StringComparison.OrdinalIgnoreCase);
        if (am || pm)
        {
            if (hasZone) return null;
            text = text[..^3];
        }
        int point = text.IndexOf('.');
        var whole = point < 0 ? text : text[..point];
        var fraction = point < 0 ? default : text[(point + 1)..];
        if (point >= 0 && (fraction.Length is < 1 or > 6 || fraction.ContainsAnyExceptInRange('0', '9'))) return null;

        int hour, minute, second = 0;
        int colon = whole.IndexOf(':');
        if (colon < 0)
        {
            if (am || pm || whole.Length is not (4 or 6) || !Digits(whole[..2], out hour) ||
                !Digits(whole.Slice(2, 2), out minute)) return null;
            if (whole.Length == 6 && !Digits(whole[4..], out second) || whole.Length == 4 && point >= 0) return null;
        }
        else
        {
            if (colon is not (1 or 2) || !Digits(whole[..colon], out hour)) return null;
            var rest = whole[(colon + 1)..];
            if (rest.Length is not (2 or 5) || !Digits(rest[..2], out minute)) return null;
            if (rest.Length == 5 && (rest[2] != ':' || !Digits(rest[3..], out second)) ||
                rest.Length == 2 && point >= 0) return null;
        }
        if (hour > 23 || minute > 59 || second > 59 || (am || pm) && hour is < 1 or > 12) return null;
        if (am || pm) hour = hour % 12 + (pm ? 12 : 0);
        int microseconds = 0;
        foreach (char digit in fraction) microseconds = microseconds * 10 + digit - '0';
        for (int i = fraction.Length; i < 6; i++) microseconds *= 10;
        return new TimeOnly(hour, minute, second, microseconds / 1000, microseconds % 1000);
    }

    private static bool Digits(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
        !text.ContainsAnyExceptInRange('0', '9');

    private static void Write(JsonElement item, string kind, Utf8JsonWriter writer)
    {
        switch (item.ValueKind)
        {
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var element in item.EnumerateArray()) Write(element, kind, writer);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in item.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    Write(property.Value, kind, writer);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.String when Canonical(item, kind) is { } temporal:
                writer.WriteStringValue(temporal);
                break;
            default:
                item.WriteTo(writer);
                break;
        }
    }
}
