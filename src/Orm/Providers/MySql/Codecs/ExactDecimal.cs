using System.Globalization;

namespace Korda.Orm.MySql;

internal static class ExactDecimal
{
    internal static decimal Parse(string text)
    {
        var digits = text.AsSpan();
        bool negative = digits.StartsWith("-");
        if (negative) digits = digits[1..];
        int point = digits.IndexOf('.');
        var integer = point < 0 ? digits : digits[..point];
        var fraction = point < 0 ? default : digits[(point + 1)..];
        if (integer.IsEmpty || integer.ContainsAnyExceptInRange('0', '9') ||
            point >= 0 && (fraction.IsEmpty || fraction.ContainsAnyExceptInRange('0', '9')))
            throw new FormatException("Invalid decimal representation.");
        integer = integer.TrimStart('0');
        fraction = fraction.TrimEnd('0');
        var sign = negative && !(integer.IsEmpty && fraction.IsEmpty) ? "-" : "";
        string canonical = string.Concat(sign, integer.IsEmpty ? "0" : integer, fraction.IsEmpty ? "" : ".", fraction);
        if (!decimal.TryParse(canonical, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var result) ||
            result.ToString("0.############################", CultureInfo.InvariantCulture) != canonical)
            throw new OverflowException("A decimal result exceeds the exact CLR decimal range or precision.");
        return result;
    }
}
