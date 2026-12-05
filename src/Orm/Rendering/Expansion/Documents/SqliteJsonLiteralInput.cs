using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonLiteralInput
{
    // The JSON carrier validated its original text. Inspect only a literal that
    // will be written verbatim. A runtime parameter can hold a different domain.
    internal static bool Proves(SqlNode source, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool dynamicPath,
        Func<JsonElement, bool> accept, bool singletonArraysOnly = false, Func<JsonElement, bool>? acceptDocument = null)
    {
        return SqliteJsonFixedInput.EveryBranch(source, branch =>
        {
            if (branch is not LiteralNode literal ||
                literal.Type != Sql.JsonType.Descriptor && literal.Type != Sql.NullableJsonType.Descriptor) return false;
            if (literal.Value is TypedLiteral.NullValue) return true;
            if (literal.Value is not TypedLiteral.TextValue { Value: var text }) return false;
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (EveryItem(root, accept, singletonArraysOnly) || acceptDocument?.Invoke(root) == true) return true;
            return !dynamicPath && steps.Count != 0 && TrySelectPortable(root, steps, out var selected) &&
                EveryItem(selected, accept, singletonArraysOnly);
        });
    }

    // Reject duplicate decoded keys, NUL and nonportable numeric siblings before
    // using a literal member or array index as proof of the selected item's type.
    internal static bool TrySelectPortable(JsonElement root, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps,
        out JsonElement selected)
    {
        selected = root;
        if (!EveryItem(root, PortableScalar, false)) return false;
        foreach (var step in steps)
        {
            if (step.Kind == '.' && selected.ValueKind == JsonValueKind.Object &&
                selected.TryGetProperty(SqliteJsonFixedInput.MemberName(step.Path), out var member))
                selected = member;
            else if (step.Kind == '[' && selected.ValueKind == JsonValueKind.Array &&
                SqliteJsonFixedInput.ElementIndex(selected.GetArrayLength(), step.Path) is { } index)
                selected = selected[index];
            else return false;
        }
        return true;
    }

    private static bool EveryItem(JsonElement item, Func<JsonElement, bool> accept, bool singletonArraysOnly)
    {
        switch (item.ValueKind)
        {
            case JsonValueKind.Array:
                return (!singletonArraysOnly || item.GetArrayLength() <= 1) &&
                    item.EnumerateArray().All(value => EveryItem(value, accept, singletonArraysOnly));
            case JsonValueKind.Object when !singletonArraysOnly:
                // SQLite and PostgreSQL select different members of an object
                // with duplicate decoded keys. PostgreSQL JSONB also rejects NUL.
                var names = new HashSet<string>(StringComparer.Ordinal);
                return item.EnumerateObject().All(p => !p.Name.Contains('\0') && names.Add(p.Name) &&
                    EveryItem(p.Value, accept, singletonArraysOnly));
            case JsonValueKind.Null:
                return true;
            default:
                return accept(item);
        }
    }

    internal static bool PortableDocument(SqlNode document) => Proves(document, [], true, PortableScalar);

    private static bool PortableScalar(JsonElement item) => item.ValueKind switch
    {
        JsonValueKind.Number => Number(item),
        JsonValueKind.String => !item.GetString()!.Contains('\0'),
        JsonValueKind.True or JsonValueKind.False => true,
        _ => false
    };

    internal static bool Number(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number) return false;
        // PostgreSQL parses JSON path numbers as NUMERIC before converting to
        // REAL/DOUBLE. A JSON lexeme outside NUMERIC's storage limits can fail
        // even when the requested path would select another member.
        var text = value.GetRawText().AsSpan().TrimStart('-');
        int e = text.IndexOfAny('e', 'E');
        int exponent = 0;
        if (e >= 0 && !int.TryParse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent)) return false;
        var coefficient = e < 0 ? text : text[..e];
        int point = coefficient.IndexOf('.');
        long whole = point < 0 ? coefficient.Length : point;
        long fraction = point < 0 ? 0 : coefficient.Length - point - 1;
        return whole + exponent <= 131072 && fraction - exponent <= 16383;
    }

    internal static bool NumericScalar(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) return Number(value);
        // Only accept SQL floating input that also has JSON number syntax.
        // NaN, hex, locale spellings and nonnumeric strings need separate rules.
        try
        {
            using var lexical = JsonDocument.Parse(value.GetString()!);
            return Number(lexical.RootElement);
        }
        catch (JsonException) { return false; }
    }

    internal static bool Temporal(JsonElement value, string target)
    {
        if (value.ValueKind != JsonValueKind.String) return false;
        string? text = value.GetString();
        var culture = CultureInfo.InvariantCulture;
        return target switch
        {
            "date" => DateOnly.TryParseExact(text, "yyyy-MM-dd", culture, DateTimeStyles.None, out _),
            "time" => TimeOnly.TryParseExact(text, "HH:mm:ss.ffffff", culture, DateTimeStyles.None, out _),
            "timestamp" => DateTime.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss.ffffff", culture, DateTimeStyles.None, out _),
            "timestamptz" => DateTime.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", culture, DateTimeStyles.None, out _),
            _ => false
        };
    }
}
