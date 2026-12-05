using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonDateMember
{
    internal static void Validate(JsonText value, string member, bool query)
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
            throw new KordaOrmException("KORM-BIND-005", "Bind", "An initialized SQLite JSON value is required.", error);
        }
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        // A lax member may select several elements of an array. Its order and
        // wrapper conversion still require an independent lowering.
        if (root.ValueKind == JsonValueKind.Array) throw Unproven();
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(member, out var item)) return;
        if (item.ValueKind is JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False) return;
        if (!query && item.ValueKind is JsonValueKind.Object or JsonValueKind.Array) return;
        if (item.ValueKind != JsonValueKind.String) throw Unproven();

        var text = item.GetString().AsSpan();
        // Canonical ISO dates retain their input spelling. A syntactically
        // identical impossible month/day is an ordinary SQL/JSON conversion error.
        if (text.Length == 10 && text[4] == '-' && text[7] == '-' &&
            !text[..4].ContainsAnyExceptInRange('0', '9') && !text.Slice(5, 2).ContainsAnyExceptInRange('0', '9') &&
            !text[8..].ContainsAnyExceptInRange('0', '9') && !text.StartsWith("0000")) return;
        var word = text.Trim(' ');
        if (word.Equals("now", StringComparison.OrdinalIgnoreCase) || word.Equals("today", StringComparison.OrdinalIgnoreCase) ||
            word.Equals("yesterday", StringComparison.OrdinalIgnoreCase) || word.Equals("tomorrow", StringComparison.OrdinalIgnoreCase))
            throw new KordaOrmException("KORM-DIALECT-001", "document.sqlite.json-path.temporal-transaction-start",
                "The selected member requires the start of the caller's transaction.");
        if (word.Length == 8 && ShortDates(word, out var mdy, out var dmy, out var ymd) && (mdy != dmy || mdy != ymd))
            throw new KordaOrmException("KORM-DIALECT-001", "document.sqlite.json-path.temporal-date-order",
                "The selected member requires a date field order unavailable in the SQLite profile.");
        throw Unproven();
    }

    private static KordaOrmException Unproven() => new("KORM-DIALECT-001", "document.sqlite.json-path.temporal-domain",
        "The selected input does not have a verified SQLite DATE conversion.");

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
