using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal enum SqlJsonFixedMatch { Error = -1, Empty = 0, Value = 1, SqlNull = 2 }

internal static class SqlJsonIntervalLiteral
{
    internal static (SqlJsonFixedMatch Match, long Microseconds)? Select(SqlNode source,
        IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool strict, bool query, int precision)
    {
        if (source is not LiteralNode literal ||
            literal.Type != Sql.JsonType.Descriptor && literal.Type != Sql.NullableJsonType.Descriptor ||
            steps.Any(step => step.Kind is not ('.' or '['))) return null;
        if (literal.Value is TypedLiteral.NullValue) return (SqlJsonFixedMatch.SqlNull, 0);
        if (literal.Value is not TypedLiteral.TextValue raw) return null;
        using var document = JsonDocument.Parse(raw.Value);
        if (!SqliteJsonLiteralInput.TrySelectPortable(document.RootElement, steps, out var item))
        {
            // A missing member is empty in lax mode and a structural error in strict mode.
            if (steps.Count > 0 && steps[^1].Kind == '.' &&
                SqliteJsonLiteralInput.TrySelectPortable(document.RootElement, steps.Take(steps.Count - 1).ToArray(), out var parent) &&
                parent.ValueKind == JsonValueKind.Object && !parent.TryGetProperty(SqliteJsonFixedInput.MemberName(steps[^1].Path), out _))
                return (strict ? SqlJsonFixedMatch.Error : SqlJsonFixedMatch.Empty, 0);
            return null;
        }
        if (query)
            while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
        if (item.ValueKind == JsonValueKind.Null)
            return (query ? SqlJsonFixedMatch.Error : SqlJsonFixedMatch.SqlNull, 0);
        if (item.ValueKind is JsonValueKind.True or JsonValueKind.False ||
            !query && item.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            return (SqlJsonFixedMatch.Error, 0);
        return TryMicroseconds(item, precision, out long micros) ? (SqlJsonFixedMatch.Value, micros) : null;
    }

    // PostgreSQL stores the day field independently of sub-day microseconds.
    // DAY TO SECOND(p) rounds only the latter field, including when the fields have opposite signs.
    internal static bool TryMicroseconds(JsonElement item, int precision, out long value)
    {
        value = 0;
        string? text = item.ValueKind switch
        {
            JsonValueKind.Number => item.GetRawText(),
            JsonValueKind.String => item.GetString(),
            _ => null
        };
        if (text is null) return false;
        var input = text.AsSpan();
        int days = 0;
        int separator = input.IndexOf(' ');
        if (separator >= 0)
        {
            if (!int.TryParse(input[..separator], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out days))
                return false;
            var rest = input[(separator + 1)..];
            int next = rest.IndexOf(' ');
            var unit = next < 0 ? rest : rest[..next];
            if (!unit.SequenceEqual("day") && !unit.SequenceEqual("days")) return false;
            input = next < 0 ? "0" : rest[(next + 1)..];
            if (next >= 0 && (input.IsEmpty || !input.Contains(':') ||
                text[0] == '-' && input[0] is not ('-' or '+'))) return false;
        }

        bool negative = input.StartsWith("-");
        if (negative || input.StartsWith("+")) input = input[1..];
        int colon = input.IndexOf(':');
        long hours = 0, minutes = 0;
        if (colon >= 0)
        {
            if (!Digits(input[..colon], 9, out hours)) return false;
            input = input[(colon + 1)..];
            if (input.Length < 4 || input[2] != ':' || !Digits(input[..2], 2, out minutes) || minutes >= 60)
                return false;
            input = input[3..];
        }
        int point = input.IndexOf('.');
        var seconds = point < 0 ? input : input[..point];
        if (!Digits(seconds, colon < 0 ? 13 : 2, out long whole) ||
            colon >= 0 && (seconds.Length != 2 || whole >= 60)) return false;
        long fraction = 0;
        if (point >= 0)
        {
            var decimalPlaces = input[(point + 1)..];
            if (!Digits(decimalPlaces, 6, out fraction)) return false;
            for (int i = decimalPlaces.Length; i < 6; i++) fraction *= 10;
        }
        Int128 time = ((Int128)hours * 3600 + minutes * 60 + whole) * 1_000_000 + fraction;
        if (negative) time = -time;
        int scale = 1;
        for (int i = precision; i < 6; i++) scale *= 10;
        Int128 adjusted = time + (time < 0 ? -scale / 2 : scale / 2);
        if (adjusted < long.MinValue || adjusted > long.MaxValue) return false;
        Int128 total = (Int128)days * 86_400_000_000 + adjusted / scale * scale;
        if (total < long.MinValue || total > long.MaxValue) return false;
        value = (long)total;
        return true;
    }

    private static bool Digits(ReadOnlySpan<char> input, int maximum, out long value)
    {
        value = 0;
        return !input.IsEmpty && input.Length <= maximum && !input.ContainsAnyExceptInRange('0', '9') &&
            long.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
