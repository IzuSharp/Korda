using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

/// <summary>Closed positional cell readers for generated nested mappings. The reader starts on the cell token.</summary>
public static class NestedJsonCells
{
    /// <summary>Reads a required Boolean token.</summary>
    public static bool Boolean(ref Utf8JsonReader r, NestedReadContext c) => r.TokenType switch
    {
        JsonTokenType.True => true, JsonTokenType.False => false, _ => throw NestedDiagnostics.Payload(c)
    };

    /// <summary>Reads a required text token and owns the unescaped string.</summary>
    public static string Text(ref Utf8JsonReader r, NestedReadContext c) => r.TokenType == JsonTokenType.String
        ? r.GetString()! : throw NestedDiagnostics.Payload(c);

    /// <summary>Reads an integer without any floating-point intermediate.</summary>
    public static long Int64(ref Utf8JsonReader r, NestedReadContext c) =>
        r.TokenType == JsonTokenType.Number && r.TryGetInt64(out var v) ? v : throw NestedDiagnostics.Payload(c);

    /// <summary>Reads a checked 32-bit integer with its declared conversion diagnostic.</summary>
    public static int Int32(ref Utf8JsonReader r, NestedReadContext c, string? conversion = null)
        => Int32(ref r, c, conversion, null);

    /// <summary>Reads the value and identifies its logical cell on conversion failure.</summary>
    public static int Int32(ref Utf8JsonReader r, NestedReadContext c, string? conversion, string? member)
    {
        if (r.TokenType != JsonTokenType.Number) throw NestedDiagnostics.Payload(c);
        return r.TryGetInt32(out int v) ? v : throw Conversion(c, conversion, member);
    }

    /// <summary>Reads a checked 16-bit integer with its declared conversion diagnostic.</summary>
    public static short Int16(ref Utf8JsonReader r, NestedReadContext c, string? conversion = null)
        => Int16(ref r, c, conversion, null);

    /// <summary>Reads the value and identifies its logical cell on conversion failure.</summary>
    public static short Int16(ref Utf8JsonReader r, NestedReadContext c, string? conversion, string? member)
    {
        if (r.TokenType != JsonTokenType.Number) throw NestedDiagnostics.Payload(c);
        return r.TryGetInt16(out short v) ? v : throw Conversion(c, conversion, member);
    }

    /// <summary>Reads a finite double with its declared conversion diagnostic.</summary>
    public static double Double(ref Utf8JsonReader r, NestedReadContext c, string? conversion = null)
        => Double(ref r, c, conversion, null);

    /// <summary>Reads the value and identifies its logical cell on conversion failure.</summary>
    public static double Double(ref Utf8JsonReader r, NestedReadContext c, string? conversion, string? member)
    {
        if (r.TokenType != JsonTokenType.Number) throw NestedDiagnostics.Payload(c);
        return r.TryGetDouble(out var v) && double.IsFinite(v) ? v : throw Conversion(c, conversion, member);
    }

    /// <summary>Reads a finite single-precision number.</summary>
    public static float Single(ref Utf8JsonReader r, NestedReadContext c)
    {
        if (r.TokenType == JsonTokenType.Number && r.TryGetSingle(out var v) && float.IsFinite(v)) return v;
        throw NestedDiagnostics.Payload(c);
    }

    /// <summary>Reads exact invariant fixed-point text and rejects rounded or out-of-facet values.</summary>
    public static decimal Decimal(ref Utf8JsonReader r, NestedReadContext c, TypeFacets facets, string? conversion = null)
        => Decimal(ref r, c, facets, conversion, null);

    /// <summary>Reads the value and identifies its logical cell on conversion failure.</summary>
    public static decimal Decimal(ref Utf8JsonReader r, NestedReadContext c, TypeFacets facets, string? conversion, string? member)
    {
        var raw = Text(ref r, c);
        ReadOnlySpan<char> digits = raw;
        if (!digits.IsEmpty && digits[0] is '-' or '+') digits = digits[1..];
        int point = digits.IndexOf('.');
        var integer = (point < 0 ? digits : digits[..point]).TrimStart('0');
        var fraction = point < 0 ? default : digits[(point + 1)..].TrimEnd('0');
        if (integer.Length > 29 || fraction.Length > 28 ||
            facets.Precision is { } precision && (integer.Length > precision - (facets.Scale ?? 0) || fraction.Length > (facets.Scale ?? 0)) ||
            !decimal.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value))
            throw Conversion(c, conversion, member);

        Span<char> canonical = stackalloc char[32];
        decimal.Abs(value).TryFormat(canonical, out int length, "0.############################", CultureInfo.InvariantCulture);
        var expected = canonical[..length];
        int separator = expected.IndexOf('.');
        var whole = (separator < 0 ? expected : expected[..separator]).TrimStart('0');
        ReadOnlySpan<char> frac = separator < 0 ? default : expected[(separator + 1)..];
        if (!integer.SequenceEqual(whole) || !fraction.SequenceEqual(frac)) throw Conversion(c, conversion, member);
        return value;
    }

    /// <summary>Reads a lowercase D-format UUID.</summary>
    public static Guid Uuid(ref Utf8JsonReader r, NestedReadContext c)
    {
        var value = Text(ref r, c);
        return Guid.TryParseExact(value, "D", out var id) && id.ToString("D") == value ? id : throw NestedDiagnostics.Payload(c);
    }

    /// <summary>Reads uppercase hexadecimal into a new byte array.</summary>
    public static byte[] Binary(ref Utf8JsonReader r, NestedReadContext c)
    {
        var value = Text(ref r, c);
        if (value.Length % 2 != 0 || value.Any(ch => ch is not (>= '0' and <= '9' or >= 'A' and <= 'F')))
            throw NestedDiagnostics.Payload(c);
        return Convert.FromHexString(value);
    }

    /// <summary>Reads an ISO calendar date.</summary>
    public static DateOnly Date(ref Utf8JsonReader r, NestedReadContext c) =>
        DateOnly.TryParseExact(Text(ref r, c), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var v)
            ? v : throw NestedDiagnostics.Payload(c);

    /// <summary>Reads a local time with six stored fractional digits and the declared precision.</summary>
    public static TimeOnly Time(ref Utf8JsonReader r, NestedReadContext c, int precision)
    {
        return TimeOnly.TryParseExact(Temporal(ref r, c, precision, false), "HH:mm:ss.ffffff", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var v) ? v : throw NestedDiagnostics.Payload(c);
    }

    /// <summary>Reads an unspecified-kind timestamp without applying a time zone.</summary>
    public static DateTime Timestamp(ref Utf8JsonReader r, NestedReadContext c, int precision) =>
        DateTime.TryParseExact(Temporal(ref r, c, precision, false), "yyyy-MM-dd'T'HH:mm:ss.ffffff", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var v) ? v : throw NestedDiagnostics.Payload(c);

    /// <summary>Reads a UTC instant with an explicit Z suffix.</summary>
    public static DateTimeOffset Instant(ref Utf8JsonReader r, NestedReadContext c, int precision) =>
        DateTimeOffset.TryParseExact(Temporal(ref r, c, precision, true), "yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var v) ? v : throw NestedDiagnostics.Payload(c);

    private static string Temporal(ref Utf8JsonReader r, NestedReadContext c, int precision, bool utc)
    {
        string value = Text(ref r, c);
        int end = value.Length - (utc ? 1 : 0);
        if ((uint)precision > 6 || end < 7 || value[end - 7] != '.' ||
            value.AsSpan(end - 6 + precision, 6 - precision).ContainsAnyExcept('0'))
            throw NestedDiagnostics.Payload(c);
        return value;
    }

    /// <summary>Reads an enveloped JSON cell and preserves SQL NULL separately from the JSON value null.</summary>
    public static JsonText? Json(ref Utf8JsonReader r, NestedReadContext c, bool nullable)
    {
        var payload = JsonSlice(ref r, c, nullable);
        try { return payload is { } value ? JsonText.ParseUtf8(value.Span) : null; }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-002") { throw NestedDiagnostics.Payload(c, error); }
    }

    /// <summary>Reads an enveloped PostgreSQL JSONB cell into owned memory.</summary>
    public static JsonbText? Jsonb(ref Utf8JsonReader r, NestedReadContext c, bool nullable)
    {
        var payload = JsonSlice(ref r, c, nullable);
        try { return payload is { } value ? JsonbText.ParseUtf8(value.Span) : null; }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-002") { throw NestedDiagnostics.Payload(c, error); }
    }

    private static ReadOnlyMemory<byte>? JsonSlice(ref Utf8JsonReader r, NestedReadContext c, bool nullable)
    {
        if (r.TokenType != JsonTokenType.StartArray || !r.Read() || r.TokenType != JsonTokenType.Number ||
            !r.TryGetInt32(out var present) || present is not (0 or 1) || !r.Read())
            throw NestedDiagnostics.Payload(c);
        ReadOnlyMemory<byte>? result = null;
        if (present == 0)
        {
            if (!nullable || r.TokenType != JsonTokenType.Null) throw NestedDiagnostics.Payload(c);
        }
        else
        {
            if (r.TokenType == JsonTokenType.EndArray) throw NestedDiagnostics.Payload(c);
            int start = checked((int)r.TokenStartIndex);
            if (!r.TrySkip()) throw NestedDiagnostics.Payload(c);
            result = c.Payload.Slice(start, checked((int)r.BytesConsumed - start));
        }
        if (!r.Read() || r.TokenType != JsonTokenType.EndArray) throw NestedDiagnostics.Payload(c);
        return result;
    }

    /// <summary>Validates an optional row's discriminator before any payload member is read.</summary>
    public static bool Presence(long? value, string path) => value switch
    {
        0 => false, 1 => true, _ => throw NestedDiagnostics.Presence(path)
    };

    private static KordaOrmException Conversion(NestedReadContext context, string? conversion, string? member)
    {
        var cell = member == null ? context : context with { Path = context.Path + "." + member };
        return conversion == null ? NestedDiagnostics.Payload(cell) : new("KORM-TYPE-005", "Nested.Convert",
            $"Conversion '{conversion}' at '{cell.Path}' is outside the target range.") { ExpressionPath = cell.Path };
    }
}
