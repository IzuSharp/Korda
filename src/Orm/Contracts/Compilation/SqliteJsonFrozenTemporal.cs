using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonFrozenTemporal
{
    internal static bool Supports(SqlTypeDescriptor result, bool sqlite = false) => result.Id.Value switch
    {
        "date" => result.Facets is { Length: null, Precision: null, Scale: null, ElementType: null, Domain: null } &&
            result.ClrIdentity == ClrTypeIdentity.FromRuntime(result.Nullability == SqlNullability.Nullable ? typeof(DateOnly?) : typeof(DateOnly)),
        "interval-day-second" when sqlite => result.Facets is
            { Length: null, Precision: null or (>= 0 and <= 6), Scale: null, ElementType: null, Domain: null } &&
            result.ClrIdentity == ClrTypeIdentity.FromRuntime(result.Nullability == SqlNullability.Nullable ? typeof(TimeSpan?) : typeof(TimeSpan)),
        "time" or "timestamp" or "timestamptz" => result.Facets is
            { Length: null, Precision: >= 0 and <= 6, Scale: null, ElementType: null, Domain: null } && result.ClrIdentity ==
            ClrTypeIdentity.FromRuntime((result.Id.Value, result.Nullability) switch
            {
                ("time", SqlNullability.Nullable) => typeof(TimeOnly?), ("time", _) => typeof(TimeOnly),
                ("timestamp", SqlNullability.Nullable) => typeof(DateTime?), ("timestamp", _) => typeof(DateTime),
                (_, SqlNullability.Nullable) => typeof(DateTimeOffset?), _ => typeof(DateTimeOffset)
            }),
        _ => false
    };

    internal static void Validate(JsonText value, JsonTemporalMemberConstraint constraint, ParameterValueConstraint use)
    {
        bool mysql = use is ParameterValueConstraint.MySqlJsonTemporalMember or ParameterValueConstraint.MySqlJsonConditionalDateMember or ParameterValueConstraint.MySqlJsonRowPathDate;
        KordaOrmException Missing(string reason) => use is ParameterValueConstraint.SqliteJsonConditionalDateMember
            or ParameterValueConstraint.MySqlJsonConditionalDateMember
            ? Unproven(mysql) : MissingContext(mysql, reason);
        ReadOnlyMemory<byte> bytes;
        try
        {
            // Input conversion precedes path selection. Let the original SQL
            // report a damaged sibling even if the chosen member says "now".
            if (!value.IsValidPostgreSqlJsonbInput()) return;
            bytes = value.ValidatedUtf8;
        }
        catch (KordaOrmException error)
        {
            throw new KordaOrmException("KORM-BIND-005", "Bind", "An initialized JSON value is required.", error);
        }
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        if (use is ParameterValueConstraint.SqliteJsonRowPathDate or ParameterValueConstraint.MySqlJsonRowPathDate)
        {
            // The database selects the actual item on each row. No individual
            // field needs to be present, but each possible result must be safe.
            if (!ProvesRowDate(root, constraint.IsQuery, mysql)) throw Unproven(mysql);
            return;
        }
        JsonElement item;
        var path = constraint.ResolvedPath ?? constraint.LiteralPath;
        bool checkValueContext = mysql && !constraint.IsQuery && constraint.ResultType.Id.Value != "timestamptz";
        if (checkValueContext && path is not null && !SqliteMemberIndexPath.Accepts(path, allowNullCharacter: false, allowArrayWildcard: true))
        {
            // Existing VALUE paths also support wildcards, methods and relative subscripts.
            // Retain their physical outcome when no string can depend on missing context.
            if (ContainsContextDependentString(root, constraint.ResultType.Id.Value)) throw Unproven(mysql);
            return;
        }
        if (path is not null || root.ValueKind == JsonValueKind.Array)
        {
            var selected = path is not null ? SqliteMemberIndexPath.Select(path, root) :
                SqliteMemberIndexPath.SelectLaxMember(root, constraint.Name!);
            if (selected.Count == 0) return;
            if (selected.Count > 1)
            {
                if (!constraint.IsQuery || constraint.UnwrappedQuery) return; // Cardinality precedes temporal conversion.
                if (constraint.ResultType.Id.Value == "interval-day-second") throw UnprovenElapsed();
                throw Unproven(mysql);
            }
            item = selected[0];
        }
        else
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(constraint.Name!, out item)) return;
        }
        if (constraint.ResultType.Id.Value == "interval-day-second")
        {
            if (constraint.IsQuery)
                while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1) item = item[0];
            if (item.ValueKind is JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False ||
                !constraint.IsQuery && item.ValueKind is JsonValueKind.Object or JsonValueKind.Array ||
                SqlJsonElapsedInput.TryMicroseconds(item, constraint.ResultType.Facets.Precision ?? 6, out _, requireInt64DayPart: true) ||
                SqlJsonElapsedInput.TryIsoDuration(item, constraint.ResultType.Facets.Precision ?? 6, out _))
                return;
            throw UnprovenElapsed();
        }
        // PostgreSQL's date input ignores the punctuation of singleton arrays.
        // VALUE still treats a selected container as a SQL/JSON conversion error.
        if (constraint.IsQuery && constraint.ResultType.Id.Value == "date")
            while (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() == 1)
                item = item[0];
        if (item.ValueKind is JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False) return;
        if (!constraint.IsQuery && item.ValueKind is JsonValueKind.Object or JsonValueKind.Array) return;
        if (item.ValueKind == JsonValueKind.Number && (constraint.ResultType.Id.Value == "date" ||
            !mysql && constraint.ResultType.Id.Value == "timestamp"))
        {
            var date = SqlJsonNumericDate.Classify(item.GetRawText());
            if (date.Kind == SqlJsonNumericDateKind.NeedsDateOrder) throw Missing("temporal-date-order");
            // The SQL conversion on MySQL and MariaDB applies its existing minimum DATE year.
            if (date.Kind == SqlJsonNumericDateKind.ConversionError ||
                date.Kind == SqlJsonNumericDateKind.CalendarDate && (!mysql || date.Year <= 9999)) return;
            throw Unproven(mysql);
        }
        if (mysql && constraint.ResultType.Id.Value == "date" && item.ValueKind == JsonValueKind.String)
        {
            string textValue = item.GetString()!;
            var stripped = textValue.AsSpan().Trim(" \t\r\n\v\f");
            if (UnprovedOrdinalDate(stripped)) throw Unproven(mysql);
            if (stripped.Length != textValue.Length)
            {
                string calendar = stripped.ToString();
                if (CanonicalShape(calendar, "date") || EnglishOrCompactDate(calendar, mysql)) return;
                if (SqlJsonTemporalContext.Missing(calendar, "date", false) is { } needed)
                {
                    var serialized = textValue.AsSpan().Trim(' ');
                    if (!constraint.IsQuery || serialized.SequenceEqual(stripped)) throw Missing(needed);
                    // A trailing escaped vertical tab is accepted after a numeric date or a relative day, but not "now".
                    // Other escaped padding on these individual words makes PostgreSQL take ON ERROR.
                    if (!stripped.Contains(' '))
                    {
                        if (!stripped.Equals("now", StringComparison.OrdinalIgnoreCase) && serialized[^1] == '\v' &&
                            serialized[..^1].TrimEnd(' ').SequenceEqual(stripped)) throw Missing(needed);
                        return;
                    }
                }
            }
        }
        if (checkValueContext)
        {
            if (item.ValueKind == JsonValueKind.String &&
                SqlJsonTemporalContext.Missing(item.GetString()!, constraint.ResultType.Id.Value, false) is { } needed)
                throw Missing(needed);
            return;
        }
        if (item.ValueKind != JsonValueKind.String) throw Unproven(mysql);

        string text = item.GetString()!;
        string kind = constraint.ResultType.Id.Value;
        if (mysql && kind == "timestamptz")
        {
            if (MySqlJsonBoundInstant.Supports(text, constraint.ResultType.Facets.Precision!.Value)) return;
            if (constraint.IsQuery && SqlJsonTemporalContext.Missing(text, kind, true) is null &&
                SqlJsonTemporalContext.Missing(text, kind, false) == "temporal-transaction-start") return;
        }
        else if (CanonicalShape(text, kind) ||
            mysql && kind == "timestamp" && CanonicalShape(text, "date") ||
            kind == "date" && EnglishOrCompactDate(text, mysql)) return;
        if (SqlJsonTemporalContext.Missing(text, kind, constraint.IsQuery) is { } reason)
            throw Missing(reason);
        if (mysql) throw Unproven(mysql);

        var word = text.AsSpan().Trim(' ');
        var decoded = word.Trim(" \t\n\r");
        bool relativeDay = decoded.Equals("today", StringComparison.OrdinalIgnoreCase) ||
            decoded.Equals("yesterday", StringComparison.OrdinalIgnoreCase) || decoded.Equals("tomorrow", StringComparison.OrdinalIgnoreCase);
        if (kind == "time" && relativeDay ||
            constraint.IsQuery && decoded.Length != word.Length && (relativeDay || decoded.Equals("now", StringComparison.OrdinalIgnoreCase)))
            return; // The serialized escapes or the day-only TIME input take SQL/JSON ON ERROR.
        if (word.Length == 8 && ShortDates(word, out var mdy, out var dmy, out var ymd) &&
            (kind == "time" || mdy is null && dmy is null && ymd is null)) return;
        throw Unproven(mysql);
    }

    private static bool ProvesNumericRowDate(string raw, bool mysql, bool query = false)
    {
        var date = SqlJsonNumericDate.Classify(raw);
        if (date.Kind != SqlJsonNumericDateKind.CalendarDate)
            return date.Kind == SqlJsonNumericDateKind.ConversionError;
        if (mysql) return date.Year is >= 1000 and <= 9999;
        return !query || date.Year <= DateOnly.MaxValue.Year;
    }

    private static bool ProvesRowDate(JsonElement item, bool query, bool mysql)
    {
        switch (item.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.True:
            case JsonValueKind.False:
                return true;
            case JsonValueKind.String:
                var dateText = item.GetString()!;
                return CanonicalShape(dateText, "date") && (!mysql || dateText[0] != '0');
            case JsonValueKind.Number:
                return ProvesNumericRowDate(item.GetRawText(), mysql, query);
            case JsonValueKind.Object when !query:
                // Only the last value of a duplicate key is visible to jsonb.
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in item.EnumerateObject().Reverse())
                    if (seen.Add(property.Name) && !ProvesRowDate(property.Value, false, mysql)) return false;
                return true;
            case JsonValueKind.Array:
                // QUERY converts the serialized item. A single short date inside
                // nested singleton arrays keeps its calendar; several dates can
                // instead make a different input to the PostgreSQL date parser.
                return (!query || item.GetArrayLength() <= 1) &&
                    (!mysql || ProvesNumericRowDate(item.GetArrayLength().ToString(CultureInfo.InvariantCulture), true)) &&
                    item.EnumerateArray().All(element => ProvesRowDate(element, query, mysql));
            default:
                return false;
        }
    }

    // PostgreSQL can read six digits followed by a three-digit ordinal day as a large year.
    // Applying MySQL's compact calendar conversion would turn a valid date into ON ERROR.
    private static bool UnprovedOrdinalDate(ReadOnlySpan<char> text)
    {
        int dot = text.IndexOf('.');
        if (PortableOrdinalDate(text)) return false;
        return dot >= 4 && text.Length - dot == 4 && DigitsOnly(text[..dot]) && DigitsOnly(text[(dot + 1)..]) &&
            (dot < 8 || text[0] == '0');
    }

    private static bool PortableOrdinalDate(ReadOnlySpan<char> text)
    {
        if (text.Length != 8 || text[0] is < '1' or > '9' || text[4] != '.' ||
            !DigitsOnly(text[..4]) || !DigitsOnly(text[5..])) return false;
        var date = SqlJsonNumericDate.Classify(text);
        return date.Kind == SqlJsonNumericDateKind.ConversionError ||
            date.Kind == SqlJsonNumericDateKind.CalendarDate && date.Year <= 9999;
    }

    private static bool EnglishOrCompactDate(string text, bool mysql)
    {
        if (text.Equals("epoch", StringComparison.OrdinalIgnoreCase)) return true;
        if (mysql && PortableOrdinalDate(text)) return true;
        ReadOnlySpan<char> numeric = text;
        if (mysql && !numeric.IsEmpty && numeric[0] is '~' or '!' or '/') numeric = numeric[1..];
        if (numeric.Length is 6 or 8 && DigitsOnly(numeric)) return true;
        int point = text.IndexOf('.');
        if (mysql && point == 8 && text[0] != '0' && DigitsOnly(text.AsSpan(0, point)) && DigitsOnly(text.AsSpan(point + 1))) return true;
        if (mysql && text.Length is >= 8 and <= 10 && DigitsOnly(text.AsSpan(0, 4)) && text[4] is '-' or '/' or '.' or ' ')
        {
            var monthAndDay = text.AsSpan(5);
            int split = monthAndDay.IndexOf(text[4]);
            if (split is 1 or 2 && monthAndDay.Length - split is 2 or 3 &&
                DigitsOnly(monthAndDay[..split]) && DigitsOnly(monthAndDay[(split + 1)..])) return true;
        }
        if (text.Length is < 10 or > 17) return false;
        string[] fields = text.Split(' ');
        if (fields.Length != 3 || fields[2].Length != 4 || !DigitsOnly(fields[2])) return false;
        bool dayFirst = char.IsAsciiDigit(text[0]);
        string month = fields[dayFirst ? 1 : 0], day = fields[dayFirst ? 0 : 1];
        if (day.Length is < 1 or > 2 || !DigitsOnly(day) || !month.All(char.IsAsciiLetter)) return false;
        var names = DateTimeFormatInfo.InvariantInfo;
        for (int i = 1; i <= 12; i++)
            if (month.Equals(names.GetMonthName(i), StringComparison.OrdinalIgnoreCase) ||
                month.Equals(names.GetAbbreviatedMonthName(i), StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static bool ContainsContextDependentString(JsonElement item, string kind) => item.ValueKind switch
    {
        JsonValueKind.String => SqlJsonTemporalContext.Missing(item.GetString()!, kind, false) is not null,
        JsonValueKind.Object => item.EnumerateObject().Any(property => ContainsContextDependentString(property.Value, kind)),
        JsonValueKind.Array => item.EnumerateArray().Any(child => ContainsContextDependentString(child, kind)),
        _ => false
    };

    private static KordaOrmException UnprovenElapsed() => new("KORM-DIALECT-001", "document.sqlite.json-path.returning",
        "The selected item does not establish an elapsed-time result.");

    private static KordaOrmException MissingContext(bool mysql, string reason) => new("KORM-DIALECT-001",
        ProviderPrefix(mysql) + reason, "The selected temporal value requires PostgreSQL context unavailable on this connection.");

    internal static bool CanonicalShape(ReadOnlySpan<char> text, string kind)
    {
        bool day = text.Length >= 10 && text[4] == '-' && text[7] == '-' && DigitsOnly(text[..4]) &&
            !text.StartsWith("0000") && DigitsOnly(text.Slice(5, 2)) && DigitsOnly(text.Slice(8, 2));
        if (kind == "date") return day && text.Length == 10;
        if (kind != "time")
        {
            if (!day || text.Length < 19 || text[10] is not (' ' or 'T')) return false;
            text = text[11..];
        }
        if (kind == "timestamptz")
        {
            int start = text.IndexOfAny("+-Zz");
            if (start < 8) return false;
            var offset = text[start..];
            if (!offset.Equals("Z", StringComparison.OrdinalIgnoreCase) && !NumericOffset(offset)) return false;
            text = text[..start];
        }
        return (text.Length == 8 || text.Length is >= 10 and <= 15 && text[8] == '.' && DigitsOnly(text[9..])) &&
            text[2] == ':' && text[5] == ':' && DigitsOnly(text[..2]) && DigitsOnly(text.Slice(3, 2)) && DigitsOnly(text.Slice(6, 2)) &&
            // PostgreSQL accepts an end-of-day clock and can normalize leap seconds.
            // Their checked wire outcomes need separate rules.
            int.Parse(text[..2], CultureInfo.InvariantCulture) < 24 && int.Parse(text.Slice(3, 2), CultureInfo.InvariantCulture) < 60 &&
            int.Parse(text.Slice(6, 2), CultureInfo.InvariantCulture) < 60;
    }

    // A structurally numeric offset can still exceed PostgreSQL's 15:59:59.
    // The SQL conversion takes ON ERROR for that case before checking the UTC carrier.
    private static bool NumericOffset(ReadOnlySpan<char> offset)
    {
        if (offset.IsEmpty || offset[0] is not ('+' or '-')) return false;
        var clock = offset[1..];
        return clock.Length switch
        {
            2 or 4 or 6 => DigitsOnly(clock),
            5 => clock[2] == ':' && DigitsOnly(clock[..2]) && DigitsOnly(clock[3..]),
            8 => clock[2] == ':' && clock[5] == ':' && DigitsOnly(clock[..2]) &&
                DigitsOnly(clock.Slice(3, 2)) && DigitsOnly(clock[6..]),
            _ => false
        };
    }

    private static bool DigitsOnly(ReadOnlySpan<char> text) => !text.ContainsAnyExceptInRange('0', '9');
    private static string ProviderPrefix(bool mysql) => mysql ? "document.mysql-family.json-path." : "document.sqlite.json-path.";
    private static KordaOrmException Unproven(bool mysql) => new("KORM-DIALECT-001",
        ProviderPrefix(mysql) + "temporal-domain",
        "The selected input does not have a verified temporal conversion.");

    internal static bool ShortDates(ReadOnlySpan<char> input, out DateOnly? mdy, out DateOnly? dmy, out DateOnly? ymd)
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

    private static bool Digits(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
        !text.ContainsAnyExceptInRange('0', '9');

}
