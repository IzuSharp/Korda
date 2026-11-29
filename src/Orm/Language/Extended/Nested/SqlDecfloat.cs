using System.Globalization;
using System.Numerics;
using System.Text;

namespace Korda.Orm;

/// <summary>An immutable SQL DECFLOAT lexical value with explicit floating and narrowing conversions.</summary>
public sealed class SqlDecfloat : SqlData, IEquatable<SqlDecfloat>
{
    // The reviewed jOOQ Decfloat stores the original data even when it is not numeric.
    private readonly Representation representation;
    private SqlDecfloat(string? data) : base(data) => representation = Representation.Parse(Data);

    /// <summary>Stores the supplied representation without restricting its exponent or coefficient to System.Decimal.</summary>
    public static SqlDecfloat ValueOf(string? data) => new(data);
    /// <summary>Preserves a SQL NULL reference.</summary>
    public static SqlDecfloat? OrNull(string? data) => data == null ? null : new(data);
    /// <summary>Whether the SQL representation denotes a signed or unsigned NaN.</summary>
    public bool IsNaN => representation.Special == "NaN";
    /// <summary>Whether the SQL representation denotes positive infinity.</summary>
    public bool IsPositiveInfinity => representation.Special == "Infinity";
    /// <summary>Whether the SQL representation denotes negative infinity.</summary>
    public bool IsNegativeInfinity => representation.Special == "-Infinity";
    /// <summary>Parses the representation using the source binary64 conversion.</summary>
    public double DoubleValue() => BitConverter.UInt64BitsToDouble(BinaryBits(52, 11));
    /// <summary>Rounds directly to binary32.</summary>
    public float FloatValue() => BitConverter.UInt32BitsToSingle((uint)BinaryBits(23, 8));
    /// <summary>Truncates finite values and saturates out-of-range binary64 values to signed 32-bit bounds.</summary>
    public int IntValue()
    {
        double v = DoubleValue();
        return double.IsNaN(v) ? 0 : v >= int.MaxValue ? int.MaxValue : v <= int.MinValue ? int.MinValue : (int)v;
    }
    /// <summary>Truncates finite values and saturates out-of-range binary64 values to signed 64-bit bounds.</summary>
    public long LongValue()
    {
        double v = DoubleValue();
        return double.IsNaN(v) ? 0L : v >= (double)long.MaxValue ? long.MaxValue : v <= long.MinValue ? long.MinValue : (long)v;
    }
    /// <summary>Compares normalized decimal coefficients and exponents, SQL specials, or exact unparsed data.</summary>
    public bool Equals(SqlDecfloat? other) => other != null && representation == other.representation;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is SqlDecfloat x && Equals(x);
    /// <inheritdoc/>
    public override int GetHashCode() => representation.GetHashCode();
    /// <inheritdoc/>
    public override string ToString() => representation.Format();

    private ulong BinaryBits(int fractionBits, int exponentBits)
    {
        // Java Number's float/double conversion accepts the Java floating literal syntax.
        int start = 0, end = Data.Length;
        while (start < end && Data[start] <= ' ') start++;
        while (end > start && Data[end - 1] <= ' ') end--;
        var text = Data.AsSpan(start, end - start);
        bool negative = text.StartsWith("-");
        if (negative || text.StartsWith("+")) text = text[1..];
        ulong sign = negative ? 1UL << (fractionBits + exponentBits) : 0;
        ulong infinity = ((1UL << exponentBits) - 1) << fractionBits;
        if (text.SequenceEqual("NaN")) return infinity | (1UL << (fractionBits - 1));
        if (text.SequenceEqual("Infinity")) return sign | infinity;
        if (text.IsEmpty) throw InvalidNumber();
        if (text[^1] is 'f' or 'F' or 'd' or 'D') text = text[..^1];
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return sign | HexBits(text[2..], fractionBits, exponentBits);
        if (!DecimalLiteral(text)) throw InvalidNumber();
        if (fractionBits == 23)
            return sign | BitConverter.SingleToUInt32Bits(float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
        return sign | BitConverter.DoubleToUInt64Bits(double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture));
    }

    private static bool DecimalLiteral(ReadOnlySpan<char> text)
    {
        int i = 0, digits = 0;
        while (i < text.Length && char.IsAsciiDigit(text[i])) { i++; digits++; }
        if (i < text.Length && text[i] == '.')
        {
            i++;
            while (i < text.Length && char.IsAsciiDigit(text[i])) { i++; digits++; }
        }
        if (digits == 0) return false;
        if (i == text.Length) return true;
        if (text[i++] is not ('e' or 'E')) return false;
        if (i < text.Length && text[i] is '+' or '-') i++;
        int mark = i;
        while (i < text.Length && char.IsAsciiDigit(text[i])) i++;
        return i == text.Length && i > mark;
    }

    private static ulong HexBits(ReadOnlySpan<char> text, int fractionBits, int exponentBits)
    {
        int marker = text.IndexOfAny('p', 'P');
        if (marker < 0) throw InvalidNumber();
        var digits = new StringBuilder();
        bool point = false;
        int fractionalDigits = 0;
        foreach (var c in text[..marker])
        {
            if (c == '.' && !point) { point = true; continue; }
            if (!char.IsAsciiHexDigit(c)) throw InvalidNumber();
            digits.Append(c); if (point) fractionalDigits++;
        }
        if (digits.Length == 0) throw InvalidNumber();
        var exp = text[(marker + 1)..];
        bool expNegative = exp.StartsWith("-");
        if (expNegative || exp.StartsWith("+")) exp = exp[1..];
        if (exp.IsEmpty) throw InvalidNumber();
        long scale = 0;
        foreach (var c in exp)
        {
            if (!char.IsAsciiDigit(c)) throw InvalidNumber();
            scale = Math.Min(10_000_000_000L, scale * 10 + c - '0');
        }
        scale = (expNegative ? -scale : scale) - 4L * fractionalDigits;
        var n = BigInteger.Parse("0" + digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        if (n.IsZero) return 0;
        int bias = (1 << (exponentBits - 1)) - 1, minimum = 1 - bias;
        long exponent = n.GetBitLength() - 1 + scale;
        ulong infinity = ((1UL << exponentBits) - 1) << fractionBits;
        if (exponent > bias) return infinity;
        if (exponent < minimum - fractionBits - 1) return 0;
        long shift = Math.Max(minimum, exponent) - fractionBits - scale;
        BigInteger rounded;
        if (shift <= 0) rounded = n << checked((int)-shift);
        else
        {
            int count = checked((int)shift);
            rounded = n >> count;
            var remainder = n - (rounded << count);
            var half = BigInteger.One << (count - 1);
            if (remainder > half || remainder == half && !rounded.IsEven) rounded++;
        }
        if (exponent < minimum) return (ulong)rounded;
        if (rounded.GetBitLength() > fractionBits + 1) { rounded >>= 1; exponent++; }
        if (exponent > bias) return infinity;
        return ((ulong)(exponent + bias) << fractionBits) | ((ulong)rounded & ((1UL << fractionBits) - 1));
    }

    private static FormatException InvalidNumber() => new("Invalid floating-point representation.");

    private sealed record Representation(string? Special, string? Raw, string Digits, bool Negative, int Scale, int Exponent)
    {
        internal static Representation Parse(string source)
        {
            var special = source.ToLowerInvariant() switch
            {
                "nan" or "+nan" or "-nan" => "NaN",
                "inf" or "+inf" or "infinity" or "+infinity" => "Infinity",
                "-inf" or "-infinity" => "-Infinity",
                _ => null
            };
            if (special != null) return new(special, null, "", false, 0, 0);
            var exponentIndex = source.IndexOfAny(['e', 'E']);
            var coefficient = exponentIndex < 0 ? source.AsSpan() : source.AsSpan(0, exponentIndex);
            bool negative = coefficient.StartsWith("-");
            if (negative || coefficient.StartsWith("+")) coefficient = coefficient[1..];
            var digits = new StringBuilder(); bool point = false; int scale = 0;
            foreach (var c in coefficient)
            {
                if (c == '.' && !point) { point = true; continue; }
                int digit = CharUnicodeInfo.GetDecimalDigitValue(c);
                if (digit < 0) return new(null, source, "", false, 0, 0);
                digits.Append((char)('0' + digit)); if (point) scale++;
            }
            if (digits.Length == 0) return new(null, source, "", false, 0, 0);
            string significant = digits.ToString().TrimStart('0');
            if (significant.Length == 0) { significant = "0"; negative = false; }
            int exponent = 0;
            if (exponentIndex >= 0 && !ParseExponent(source.AsSpan(exponentIndex + 1), out exponent))
                return new(null, null, significant, negative, scale, 0);
            exponent = unchecked(exponent + significant.Length - scale - 1);
            if (significant != "0") significant = significant.TrimEnd('0');
            return new(null, null, significant, negative, significant.Length - 1, exponent);
        }

        private static bool ParseExponent(ReadOnlySpan<char> input, out int exponent)
        {
            exponent = 0;
            bool negative = input.StartsWith("-");
            if (negative || input.StartsWith("+")) input = input[1..];
            if (input.IsEmpty) return false;
            long n = 0;
            foreach (var c in input)
            {
                int d = CharUnicodeInfo.GetDecimalDigitValue(c);
                if (d < 0 || (n = n * 10 + d) > (negative ? 2147483648L : int.MaxValue)) return false;
            }
            exponent = (int)(negative ? -n : n); return true;
        }

        internal string Format()
        {
            if (Special != null || Raw != null) return Special ?? Raw!;
            string sign = Negative ? "-" : "";
            int adjustment = Digits.Length - Scale - 1;
            string coefficient;
            if (Scale == 0) coefficient = Digits;
            else if (adjustment >= -6)
                coefficient = adjustment >= 0 ? Digits.Insert(adjustment + 1, ".") : "0." + new string('0', -adjustment - 1) + Digits;
            else coefficient = Digits.Length == 1 ? Digits + "E" + adjustment.ToString(CultureInfo.InvariantCulture)
                : Digits.Insert(1, ".") + "E" + adjustment.ToString(CultureInfo.InvariantCulture);
            return sign + coefficient + (Exponent == 0 ? "" : "E" + Exponent.ToString(CultureInfo.InvariantCulture));
        }
    }
}
