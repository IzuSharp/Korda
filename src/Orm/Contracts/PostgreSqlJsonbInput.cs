using System.Text.Json;

namespace Korda.Orm;

internal static class PostgreSqlJsonbInput
{
    // JsonText already checks UTF-8, JSON syntax, paired surrogates and depth.
    // Scan the original tokens so duplicate keys and unselected members still participate.
    internal static bool Accepts(ReadOnlySpan<byte> validated)
    {
        var reader = new Utf8JsonReader(validated);
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.Number && !AcceptsNumber(reader.ValueSpan))
                return false;
            if (reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName &&
                reader.ValueIsEscaped && ContainsNullEscape(reader.ValueSpan))
                return false;
        }
        return true;
    }

    private static bool ContainsNullEscape(ReadOnlySpan<byte> text)
    {
        int slash;
        while ((slash = text.IndexOf((byte)'\\')) >= 0)
        {
            var escape = text[(slash + 1)..];
            if (escape.StartsWith("u0000"u8)) return true;
            text = escape[1..];
        }
        return false;
    }

    private static bool AcceptsNumber(ReadOnlySpan<byte> token)
    {
        const int maxWholeDigits = 131072, maxScale = 16383;
        int marker = token.IndexOfAny((byte)'e', (byte)'E');
        if (marker < 0 && token.Length <= maxScale) return true;
        int exponent = 0;
        if (marker >= 0)
        {
            var digits = token[(marker + 1)..];
            bool negative = digits[0] == '-';
            if (negative || digits[0] == '+') digits = digits[1..];
            // PostgreSQL 18 numeric.c rejects the exponent above INT_MAX / 2, even for zero.
            long magnitude = 0;
            foreach (byte digit in digits)
            {
                magnitude = magnitude * 10 + digit - '0';
                if (magnitude > int.MaxValue / 2) return false;
            }
            exponent = negative ? -(int)magnitude : (int)magnitude;
            token = token[..marker];
        }
        if (token[0] == '-') token = token[1..];
        int point = token.IndexOf((byte)'.');
        var integer = point < 0 ? token : token[..point];
        var fraction = point < 0 ? default : token[(point + 1)..];
        // PostgreSQL keeps the display scale, including written trailing zeros.
        if (fraction.Length - exponent > maxScale) return false;
        var significant = integer.TrimStart((byte)'0');
        if (!significant.IsEmpty) return significant.Length + exponent <= maxWholeDigits;
        var fractionalDigits = fraction.TrimStart((byte)'0');
        return fractionalDigits.IsEmpty || exponent - (fraction.Length - fractionalDigits.Length) <= maxWholeDigits;
    }
}
