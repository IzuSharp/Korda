using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonAbsoluteDate
{
    // These complete date spellings have the same Gregorian result for MDY,
    // DMY and YMD, independently of the session timezone and transaction date.
    internal static bool Accepts(JsonElement item)
    {
        if (item.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)) return false;
        string value = item.ValueKind == JsonValueKind.String ? item.GetString()! : item.GetRawText();
        // PostgreSQL 18 bounds date input with MAXDATELEN in utils/datetime.h.
        if (value.Length > 128) return false;
        var word = value.AsSpan().Trim(" \t\r\n\f\v");
        if (word.Equals("epoch", StringComparison.OrdinalIgnoreCase)) return true;
        if (word.Length > 1 && word[0] is 'J' or 'j')
            return Digits(word[1..], out int julian) && julian is >= 1721426 and <= 5373484;
        if (word.Length < 7 || !Digits(word[..4], out int year) || year == 0) return false;
        if (word.Length == 8 && Digits(word[4..6], out int compactMonth) && Digits(word[6..], out int compactDay))
            return Valid(year, compactMonth, compactDay);
        char separator = word[4];
        if (separator is not ('-' or '/' or '.')) return false;
        var rest = word[5..];
        int split = rest.IndexOf(separator);
        if (split < 0)
        {
            // PostgreSQL accepts ordinal 366 in a common year as the following January 1.
            return rest.Length == 3 && Digits(rest, out int ordinal) && ordinal is >= 1 and <= 366 &&
                (year < 9999 || ordinal <= 365);
        }
        return split is 1 or 2 && rest.Length - split - 1 is 1 or 2 && Digits(rest[..split], out int month) &&
            Digits(rest[(split + 1)..], out int day) && Valid(year, month, day);
    }

    private static bool Digits(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
        !text.ContainsAnyExceptInRange('0', '9');

    private static bool Valid(int year, int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);

    internal static void Write(bool query, ISqlWriter writer)
    {
        // QUERY passes the serialized item, including a singleton wrapper.
        // VALUE rejects an array; its JSON null is a SQL NULL, distinct from a missing item.
        string unwrap = query ? " UNION ALL SELECT v -> 0 FROM item WHERE json_type(v)='array' AND json_array_length(v)=1" : "";
        string last = query ? " WHERE json_type(v)<>'array' OR json_array_length(v)<>1" : "";
        writer.Write($$"""
            CASE WHEN j IS NULL THEN NULL WHEN json_type(j)='null' THEN {{(query ? "1" : "0")}} ELSE
            (WITH RECURSIVE item(v) AS (SELECT j{{unwrap}}),
              words(w) AS (
                SELECT replace(replace(lower(trim(CASE json_type(v) WHEN 'text' THEN v ->> '$' WHEN 'integer' THEN v END,
                  char(9,10,11,12,13,32))),'/','-'),'.','-') FROM item{{last}}
              ),
              fields(w,rest,split) AS (SELECT w,substr(w,6),instr(substr(w,6),'-') FROM words)
              SELECT CASE WHEN w IS NULL THEN 1 WHEN w='epoch' THEN '1970-01-01'
                WHEN substr(w,1,1)='j' THEN date(CAST(substr(w,2) AS INTEGER))
                WHEN instr(w,'-')=0 THEN substr(w,1,4)||'-'||substr(w,5,2)||'-'||substr(w,7,2)
                WHEN split=0 THEN date(substr(w,1,4)||'-01-01',printf('+%d days',CAST(rest AS INTEGER)-1))
                ELSE printf('%s-%02d-%02d',substr(w,1,4),CAST(substr(rest,1,split-1) AS INTEGER),
                  CAST(substr(rest,split+1) AS INTEGER)) END FROM fields) END
            """);
    }
}
