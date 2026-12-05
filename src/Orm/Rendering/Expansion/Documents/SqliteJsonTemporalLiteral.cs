using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonTemporalLiteral
{
    // Normalize fixed data only when the selected clock value is independent of the
    // database or host timezone. Keep its JSON shape and SQL path evaluation intact.
    internal static SqlNode? Normalize(SqlNode source, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps,
        bool dynamicPath, bool query, SqliteJsonTemporalReturning target)
    {
        if (!SqliteJsonLiteralInput.Proves(source, steps, dynamicPath,
                value => Canonical(value, target.Kind, target.Precision) is not null, singletonArraysOnly: query,
                acceptDocument: query ? AcceptsCalendarArray : null)) return null;
        return Rewrite(source);

        // A member or index can select one complete calendar from this flat
        // list. Selecting the list supplies multiple complete dates to the
        // temporal input function, which takes ON ERROR for every date order.
        bool AcceptsCalendarArray(JsonElement root)
        {
            if (!dynamicPath && TryDateClockPair(root, steps, target, out _, out _)) return true;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() < 2) return false;
            foreach (var element in root.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.String) return false;
                var text = element.GetString().AsSpan().Trim(' ');
                if (!ShortDates(text, out _, out _, out _) && !(text.Length >= 10 &&
                    DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
                    return false;
                if (Canonical(element, target.Kind, target.Precision) is null) return false;
            }
            return true;
        }

        // The proof admits only immutable JSON literals and their original CASE,
        // COALESCE and nullability wrappers. Leave every condition and operand in
        // place so SQL still chooses the document and evaluates its inputs once.
        SqlNode Rewrite(SqlNode node)
        {
            switch (node)
            {
                case CaseNode choice:
                    return choice with
                    {
                        Branches = [.. choice.Branches.Select(branch => branch with { Result = Rewrite(branch.Result) })],
                        Else = choice.Else is null ? null : Rewrite(choice.Else)
                    };
                case FunctionNode { Function: FunctionId.Coalesce } coalesce:
                    return coalesce with { Arguments = [.. coalesce.Arguments.Select(Rewrite)] };
                case NullabilityNode nullable:
                    return nullable with { Value = Rewrite(nullable.Value) };
                case LiteralNode { Value: TypedLiteral.TextValue original } literal:
                    using (var document = JsonDocument.Parse(original.Value))
                    {
                        var output = new ArrayBufferWriter<byte>();
                        JsonElement selected = default;
                        string? combined = null;
                        if (query && !dynamicPath) TryDateClockPair(document.RootElement, steps, target, out selected, out combined);
                        using (var writer = new Utf8JsonWriter(output))
                            Write(document.RootElement, target, writer, selected, combined);
                        return literal with { Value = new TypedLiteral.TextValue(Encoding.UTF8.GetString(output.WrittenSpan)) };
                    }
                default:
                    return node; // A proved SQL NULL literal has no JSON to normalize.
            }
        }
    }

    private static bool TryDateClockPair(JsonElement root, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps,
        SqliteJsonTemporalReturning target, out JsonElement item, out string? combined)
    {
        combined = null;
        if (!SqliteJsonLiteralInput.TrySelectPortable(root, steps, out item)) return false;
        while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
        if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() != 2 ||
            item[0].ValueKind != JsonValueKind.String || item[1].ValueKind != JsonValueKind.String) return false;
        string day = item[0].GetString()!, clock = item[1].GetString()!;
        if (!DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ||
            clock.Length < 8 || clock[2] != ':' || clock[5] != ':') return false;
        var local = clock.AsSpan();
        if (!StripOffset(ref local, out var offset) || local.Length > 8 && local[8] != '.' ||
            !LocalClock(local, offset.HasValue).HasValue) return false;
        // The punctuation surrounding these two complete fields is skipped by the
        // temporal input function. Reversed fields and arbitrary fragments have
        // different behavior and need a separate proof.
        combined = Canonical(day + " " + clock, target.Kind, target.Precision);
        return combined is not null;
    }

    internal static string? ConversionRestriction(SqlNode source, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps,
        bool query, string kind)
    {
        if (source is not LiteralNode { Value: TypedLiteral.TextValue literal } json ||
            json.Type != Sql.JsonType.Descriptor && json.Type != Sql.NullableJsonType.Descriptor) return null;
        using var document = JsonDocument.Parse(literal.Value);
        if (!SqliteJsonLiteralInput.TrySelectPortable(document.RootElement, steps, out var item)) return null;
        if (!query && item.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            return "invalid-temporal-literal";
        // QUERY coerces the serialized singleton through the temporal type. VALUE rejects a container.
        while (query && item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
        if (item.ValueKind != JsonValueKind.String) return null;
        var text = item.GetString().AsSpan().Trim(' ');
        if (InvalidCompactClockWithOffset(text)) return "invalid-temporal-literal";
        bool relativeDay = text.Equals("today", StringComparison.OrdinalIgnoreCase) ||
            text.Equals("tomorrow", StringComparison.OrdinalIgnoreCase) || text.Equals("yesterday", StringComparison.OrdinalIgnoreCase);
        if (text.Equals("now", StringComparison.OrdinalIgnoreCase) || relativeDay && kind != "time")
            return "temporal-transaction-start";
        // These date input keywords have no TIME value. Their conversion is an ordinary SQL/JSON error.
        if (kind == "time" && (relativeDay || text.Equals("epoch", StringComparison.OrdinalIgnoreCase)))
            return "invalid-temporal-literal";
        if (text.Length == 10 && text[4] == '-' && text[7] == '-' && Digits(text[..4], out int year) && year > 0 &&
            Digits(text.Slice(5, 2), out _) && Digits(text[8..], out _) &&
            (kind == "time" || !DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            return "invalid-temporal-literal";

        if (ShortDates(text, out var mdy, out var dmy, out var ymd))
        {
            if (kind == "time" && text.Length == 8) return "invalid-temporal-literal";
            var suffix = text[8..];
            bool knownClock = suffix.IsEmpty;
            if (suffix.StartsWith(" "))
            {
                suffix = suffix[1..];
                knownClock = StripOffset(ref suffix, out var zone) && suffix.Contains(':') && LocalClock(suffix, zone.HasValue).HasValue;
            }
            if (knownClock)
            {
                if (mdy is null && dmy is null && ymd is null) return "invalid-temporal-literal";
                // TIME discards the calendar date only after PostgreSQL validates it.
                bool dependsOnOrder = kind == "time" ? mdy is null || dmy is null || ymd is null : mdy != dmy || mdy != ymd;
                if (dependsOnOrder) return "temporal-date-order";
            }
        }

        // A valid local ISO date or date/time needs the session zone only when interpreted as an instant.
        if (kind == "timestamptz" && StripOffset(ref text, out var offset) && offset is null &&
            Canonical(item, "timestamp") is not null) return "temporal-session-zone";
        return null;
    }

    private static bool ShortDates(ReadOnlySpan<char> input, out DateOnly? mdy, out DateOnly? dmy, out DateOnly? ymd)
    {
        mdy = dmy = ymd = null;
        if (input.Length < 8 || input[2] != '/' || input[5] != '/' ||
            input.Length > 8 && input[8] != ' ' || !Digits(input[..2], out int first) ||
            !Digits(input.Slice(3, 2), out int second) || !Digits(input.Slice(6, 2), out int last)) return false;
        mdy = Calendar(last, first, second);
        dmy = Calendar(last, second, first);
        ymd = Calendar(first, second, last);
        return true;

        static DateOnly? Calendar(int shortYear, int month, int day)
        {
            // PostgreSQL maps the two-digit year through 2069, then resumes at 1970.
            int year = shortYear + (shortYear < 70 ? 2000 : 1900);
            return month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month)
                ? new DateOnly(year, month, day) : null;
        }
    }

    internal static bool InvalidCompactClockWithOffset(ReadOnlySpan<char> input)
    {
        input = input.Trim(' ');
        // PostgreSQL reads HHMMSS-HH as one field. After a complete date the
        // remaining offset minutes cannot start a second time or date field.
        if (input.Length is < 22 or > 26 || input[10] is not (' ' or 'T') || input[17] != '-' ||
            !input[18..].Contains(':') || input.Slice(11, 6).ContainsAnyExceptInRange('0', '9'))
            return false;
        return DateOnly.TryParseExact(input[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                   DateTimeStyles.None, out _) &&
               LocalClock(input.Slice(11, 6), true).HasValue &&
               StripOffset(ref input, out var offset) && offset.HasValue && input.Length == 17;
    }

    internal static string? Canonical(JsonElement item, string kind, int precision = 6)
        => item.ValueKind == JsonValueKind.String ? Canonical(item.GetString()!, kind, precision) : null;

    private static string? Canonical(string text, string kind, int precision)
    {
        // Ordinary ASCII space survives JSON serialization and PostgreSQL's
        // temporal scanner skips it. Escaped control whitespace remains significant for QUERY.
        text = text.Trim(' ');
        var input = text.AsSpan();
        // An absolute calendar result requires agreement across MDY, DMY and
        // YMD. A local TIME discards the date, so it only needs every possible
        // order to be valid. The clock parser below excludes named zones.
        if (ShortDates(input, out var mdy, out var dmy, out var ymd) && mdy is { } localDate && dmy.HasValue && ymd.HasValue &&
            (kind == "time" || mdy == dmy && mdy == ymd))
        {
            text = localDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + text[8..];
            input = text.AsSpan();
        }
        if (input.Equals("epoch", StringComparison.OrdinalIgnoreCase))
            return kind switch { "date" => "1970-01-01", "timestamp" => "1970-01-01T00:00:00.000000",
                "timestamptz" => "1970-01-01T00:00:00.000000Z", _ => null };
        if (!StripOffset(ref input, out TimeSpan? offset)) return null;
        bool negativeOffset = offset.HasValue && text[input.Length] == '-';
        bool colonOffset = negativeOffset && text.AsSpan(input.Length + 1).Contains(':');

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

        // A minus sign after compact digits changes PostgreSQL's tokenization.
        // HHMMSS-04:30 fails even though HHMMSS-0430 and HHMMSS.0-04:30 parse.
        if (negativeOffset && (input.Length == 4 || input.Length == 6 && colonOffset) &&
            !input.Contains(':') && !input.Contains('.')) return null;
        if (LocalClock(input, offset.HasValue) is not { } clock) return null;
        var culture = CultureInfo.InvariantCulture;
        if (kind == "date") return date.ToString("yyyy-MM-dd", culture);
        if (kind == "time") return clock.ToString("HH:mm:ss.ffffff", culture);
        var stamp = date.ToDateTime(clock);
        if (kind == "timestamp") return stamp.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff", culture);
        if (offset is null) return null;
        long utcTicks = stamp.Ticks - offset.Value.Ticks;
        if (utcTicks >= 0 && utcTicks <= DateTime.MaxValue.Ticks)
            return new DateTime(utcTicks, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", culture);

        // A positive source offset can place the instant in 1 BC. PostgreSQL
        // rounds before checking the physical carrier. An exact tie before
        // its 2000 epoch rounds away from midnight at the start of year 1.
        long quantum = TimeSpan.TicksPerMicrosecond;
        for (int p = precision; p < 6; p++) quantum *= 10;
        if (utcTicks < 0 && utcTicks > -quantum / 2) return "0001-01-01T00:00:00.000000Z";

        // The validated source is within years 1..9999 and its explicit zone
        // is less than one day. Only the adjacent UTC calendar day is possible.
        string day = utcTicks < 0 ? "0000-12-31" : "10000-01-01";
        long timeOfDay = (utcTicks % TimeSpan.TicksPerDay + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay;
        return day + new TimeOnly(timeOfDay).ToString("'T'HH:mm:ss.ffffff'Z'", culture);
    }

    private static bool StripOffset(ref ReadOnlySpan<char> input, out TimeSpan? offset)
    {
        offset = null;
        if (input.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
        {
            input = input[..^1];
            offset = TimeSpan.Zero;
            return true;
        }
        int sign = input.LastIndexOfAny('+', '-');
        // The hyphens in an ISO calendar date are not zone delimiters.
        if (sign < 0 || sign <= 7 && input.Length >= 10 && input[4] == '-' && input[7] == '-') return true;
        var zone = input[(sign + 1)..];
        int colon = zone.IndexOf(':');
        int hourLength = colon >= 0 ? colon : zone.Length;
        if (colon < 0 && hourLength > 2) hourLength -= 2;
        if (hourLength is not (1 or 2) || !Digits(zone[..hourLength], out int hours) || hours > 15) return false;
        int minutes = 0, seconds = 0;
        if (colon >= 0)
        {
            var rest = zone[(colon + 1)..];
            if (rest.Length is not (2 or 5) || !Digits(rest[..2], out minutes) ||
                rest.Length == 5 && (rest[2] != ':' || !Digits(rest[3..], out seconds))) return false;
        }
        else if (zone.Length > 2 && !Digits(zone[hourLength..], out minutes)) return false;
        if (minutes > 59 || seconds > 59) return false;
        var value = new TimeSpan(hours, minutes, seconds);
        offset = input[sign] == '-' ? -value : value;
        input = input[..sign];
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

    private static void Write(JsonElement item, SqliteJsonTemporalReturning target, Utf8JsonWriter writer,
        JsonElement selected, string? combined)
    {
        if (combined is not null && item.Equals(selected))
        {
            writer.WriteStartArray();
            writer.WriteStringValue(combined);
            writer.WriteEndArray();
            return;
        }
        switch (item.ValueKind)
        {
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var element in item.EnumerateArray()) Write(element, target, writer, selected, combined);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in item.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    Write(property.Value, target, writer, selected, combined);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.String when Canonical(item, target.Kind, target.Precision) is { } temporal:
                writer.WriteStringValue(temporal);
                break;
            default:
                item.WriteTo(writer);
                break;
        }
    }
}
