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
        if (kind == "timestamptz") return Utc(text);
        var input = text.AsSpan();
        int originalLength = input.Length;
        if (input.EndsWith("Z", StringComparison.Ordinal)) input = input[..^1];
        else if (input.Length >= 6 && input[^3] == ':' && input[^6] is '+' or '-')
        {
            var suffix = input[^5..];
            if (!Digits(suffix[..2], out int hours) || !Digits(suffix[3..], out int minutes) ||
                minutes > 59 || hours > 14 || hours == 14 && minutes != 0) return null;
            input = input[..^6];
        }
        bool hasZone = originalLength != input.Length;
        string prefix = "";
        if (kind == "timestamp")
        {
            if (input.Length < 10 || !DateOnly.TryParseExact(input[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _)) return null;
            prefix = input[..10].ToString() + "T";
            if (input.Length == 10) return input.Length == text.Length ? prefix + "00:00:00.000000" : null;
            if (input[10] is not ('T' or ' ')) return null;
            input = input[11..];
        }
        var clock = LocalClock(input, hasZone);
        return clock is null ? null : prefix + clock;
    }

    private static string? LocalClock(ReadOnlySpan<char> text, bool hasZone)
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
        string clock = new TimeOnly(hour, minute, second).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        return clock + "." + fraction.ToString().PadRight(6, '0');
    }

    private static bool Digits(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
        !text.ContainsAnyExceptInRange('0', '9');

    private static string? Utc(string text)
    {
        bool zulu = text.EndsWith('Z');
        int end = text.Length - (zulu ? 1 : 6);
        if (end < 19 || !zulu && text[end] is not ('-' or '+')) return null;
        if (end > 19 && (end is < 21 or > 26 || text[19] != '.' || text.AsSpan(20, end - 20).ContainsAnyExceptInRange('0', '9')))
            return null;
        string format = end == 19 ? "yyyy-MM-dd'T'HH:mm:ss" : "yyyy-MM-dd'T'HH:mm:ss.FFFFFF";
        return DateTimeOffset.TryParseExact(text, format + (zulu ? "'Z'" : "zzz"), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var instant)
            ? instant.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) : null;
    }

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
