using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonFrozenTemporal
{
    internal static bool Supports(SqlTypeDescriptor result) => result.Id.Value switch
    {
        "date" => result.Facets is { Length: null, Precision: null, Scale: null, ElementType: null, Domain: null } &&
            result.ClrIdentity == ClrTypeIdentity.FromRuntime(result.Nullability == SqlNullability.Nullable ? typeof(DateOnly?) : typeof(DateOnly)),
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

    internal static void Validate(JsonText value, JsonTemporalMemberConstraint constraint, bool mysql = false)
    {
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
        JsonElement item;
        if (constraint.ResolvedPath is { } path)
        {
            var selected = SqliteMemberIndexPath.Select(path, root);
            if (selected.Count == 0) return;
            if (selected.Count > 1)
            {
                if (!constraint.IsQuery) return; // JSON_VALUE takes its multi-item error policy.
                throw Unproven(mysql);
            }
            item = selected[0];
        }
        else
        {
            if (root.ValueKind == JsonValueKind.Array) throw Unproven(mysql);
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(constraint.Name!, out item)) return;
        }
        if (item.ValueKind is JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False) return;
        if (!constraint.IsQuery && item.ValueKind is JsonValueKind.Object or JsonValueKind.Array) return;
        if (item.ValueKind != JsonValueKind.String) throw Unproven(mysql);

        var selectedText = item.GetString()!;
        var text = selectedText.AsSpan();
        string kind = constraint.ResultType.Id.Value;
        if (mysql && kind == "timestamptz")
        {
            if (MySqlJsonBoundInstant.Supports(selectedText, constraint.ResultType.Facets.Precision!.Value)) return;
            if (constraint.IsQuery && SqlJsonTemporalContext.Missing(selectedText, kind, true) is null &&
                SqlJsonTemporalContext.Missing(selectedText, kind, false) == "temporal-transaction-start") return;
        }
        else if (CanonicalShape(text, kind)) return;
        if (mysql)
        {
            if (SqlJsonTemporalContext.Missing(selectedText, kind, constraint.IsQuery) is { } missing)
                throw new KordaOrmException("KORM-DIALECT-001", "document.mysql-family.json-path." + missing,
                    "The selected temporal value requires PostgreSQL context unavailable on this connection.");
            throw Unproven(mysql);
        }
        var word = text.Trim(' ');
        bool relativeDay = word.Equals("today", StringComparison.OrdinalIgnoreCase) ||
            word.Equals("yesterday", StringComparison.OrdinalIgnoreCase) || word.Equals("tomorrow", StringComparison.OrdinalIgnoreCase);
        if (word.Equals("now", StringComparison.OrdinalIgnoreCase) || relativeDay && kind != "time")
            throw Context("temporal-transaction-start", "The selected member requires the start of the caller's transaction.");
        if (kind == "time" && relativeDay) return; // SQL/JSON ON ERROR.
        if (word.Length == 8 && ShortDates(word, out var mdy, out var dmy, out var ymd))
        {
            if (kind == "time" || mdy is null && dmy is null && ymd is null) return;
            if (mdy != dmy || mdy != ymd)
                throw Context("temporal-date-order", "The selected member requires an unavailable date field order.");
        }
        if (kind == "timestamptz" && (DateOnly.TryParseExact(word, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ||
            DateTime.TryParseExact(word, ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.ffffff", "yyyy-MM-dd HH:mm:ss.ffffff"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            throw Context("temporal-session-zone", "An unzoned local calendar requires the session time zone.");
        throw Unproven(mysql);
    }

    private static bool CanonicalShape(ReadOnlySpan<char> text, string kind)
    {
        bool day = text.Length >= 10 && text[4] == '-' && text[7] == '-' && DigitsOnly(text[..4]) &&
            !text.StartsWith("0000") && DigitsOnly(text.Slice(5, 2)) && DigitsOnly(text.Slice(8, 2));
        if (kind == "date") return day && text.Length == 10;
        if (kind != "time")
        {
            if (!day || text.Length < 26 || text[10] is not (' ' or 'T')) return false;
            text = text[11..];
        }
        if (kind == "timestamptz")
        {
            if (text.Length < 16) return false;
            var offset = text[15..];
            if (!offset.Equals("Z", StringComparison.OrdinalIgnoreCase) &&
                !(offset is "+00" or "-00" or "+0000" or "-0000" or "+00:00" or "-00:00")) return false;
            text = text[..15];
        }
        return text.Length == 15 && text[2] == ':' && text[5] == ':' && text[8] == '.' &&
            DigitsOnly(text[..2]) && DigitsOnly(text.Slice(3, 2)) && DigitsOnly(text.Slice(6, 2)) && DigitsOnly(text[9..]) &&
            // PostgreSQL accepts an end-of-day clock and can normalize leap seconds.
            // Their checked wire outcomes need separate rules.
            int.Parse(text[..2], CultureInfo.InvariantCulture) < 24 && int.Parse(text.Slice(3, 2), CultureInfo.InvariantCulture) < 60 &&
            int.Parse(text.Slice(6, 2), CultureInfo.InvariantCulture) < 60;
    }

    private static bool DigitsOnly(ReadOnlySpan<char> text) => !text.ContainsAnyExceptInRange('0', '9');
    private static KordaOrmException Context(string kind, string message) => new("KORM-DIALECT-001", "document.sqlite.json-path." + kind, message);
    private static KordaOrmException Unproven(bool mysql) => new("KORM-DIALECT-001",
        (mysql ? "document.mysql-family.json-path." : "document.sqlite.json-path.") + "temporal-domain",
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
