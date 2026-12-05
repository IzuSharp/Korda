using System.Globalization;

namespace Korda.Orm;

internal enum SqlJsonNumericDateKind { Unproven, ConversionError, NeedsDateOrder, CalendarDate }

internal readonly record struct SqlJsonNumericDate(SqlJsonNumericDateKind Kind, int Year = 0, int Month = 0, int Day = 0)
{
    // A PostgreSQL jsonb number has a decimal display scale, including written
    // trailing zeros. DATE parses its printed digits, independently of binary64.
    // PostgreSQL 18 datetime.c DecodeDate, DecodeNumberField and ValidateDate.
    internal static SqlJsonNumericDate Classify(ReadOnlySpan<char> token)
    {
        int exponentAt = token.IndexOfAny('e', 'E');
        int exponent = 0;
        if (exponentAt >= 0)
        {
            if (!int.TryParse(token[(exponentAt + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
                return new(SqlJsonNumericDateKind.Unproven);
            token = token[..exponentAt];
        }
        bool negative = token.StartsWith("-");
        if (negative) token = token[1..];
        int dot = token.IndexOf('.');
        int integerLength = dot < 0 ? token.Length : dot;
        int fractionLength = dot < 0 ? 0 : token.Length - dot - 1;
        long scale = Math.Max(0L, (long)fractionLength - exponent);
        if (scale is not (0 or 3)) return new(SqlJsonNumericDateKind.ConversionError);

        int leading = 0;
        foreach (char digit in token)
        {
            if (digit == '.') continue;
            if (digit != '0') break;
            leading++;
        }
        bool zero = leading == integerLength + fractionLength;
        if (negative && !zero) return new(SqlJsonNumericDateKind.ConversionError);
        long decimalPosition = (long)integerLength + exponent;
        long width = zero ? 1 : Math.Max(1, decimalPosition - leading);
        // PostgreSQL date_in parses the printed number in a MAXDATELEN (128-byte) buffer.
        // Leading JSON zeros, decimal shifts and exponents have already been normalized by jsonb.
        if (width + (scale == 0 ? 0 : scale + 1) > 128)
            return new(SqlJsonNumericDateKind.ConversionError);
        if (scale == 0)
        {
            if (width < 6 || width is 12 or 13) return new(SqlJsonNumericDateKind.ConversionError);
            int calendarMonth = Read(token, dot, decimalPosition - 4, 2);
            int day = Read(token, dot, decimalPosition - 2, 2);
            if (calendarMonth is < 1 or > 12 || day < 1 || day > Days(2000, calendarMonth))
                return new(SqlJsonNumericDateKind.ConversionError);
            // A compact year is parsed using atoi. Preserve platform-specific narrowing
            // when it can affect the result; an in-range ten-digit year is already too large.
            if (width > 11)
                return new(width == 14 && FitsPositiveInt32(token, dot, decimalPosition - width)
                    ? SqlJsonNumericDateKind.ConversionError : SqlJsonNumericDateKind.Unproven);
            int year = Read(token, dot, decimalPosition - width, (int)width - 4);
            if (width == 6) year += year < 70 ? 2000 : 1900;
            return Calendar(year, calendarMonth, day);
        }

        int ordinal = Read(token, dot, decimalPosition, 3);
        if (ordinal is < 1 or > 366) return new(SqlJsonNumericDateKind.ConversionError);
        // Only YMD interprets the first one or two digits as a year, allowing
        // the following three digits to complete the date as an ordinal.
        if (width <= 2) return new(SqlJsonNumericDateKind.NeedsDateOrder);
        // Ordinal years are parsed using strtoint, which checks signed overflow.
        if (width > 10 || width == 10 && !FitsPositiveInt32(token, dot, decimalPosition - width))
            return new(SqlJsonNumericDateKind.ConversionError);
        if (width > 7) return new(SqlJsonNumericDateKind.Unproven);
        int ordinalYear = Read(token, dot, decimalPosition - width, (int)width);
        // The native date-to-Julian calculation can wrap for much larger years.
        if (ordinalYear is < 1 or > 5_874_897) return new(SqlJsonNumericDateKind.Unproven);
        int month = 1;
        while (ordinal > Days(ordinalYear, month))
        {
            ordinal -= Days(ordinalYear, month);
            if (++month > 12) { month = 1; ordinalYear++; }
        }
        return Calendar(ordinalYear, month, ordinal);
    }

    private static bool FitsPositiveInt32(ReadOnlySpan<char> mantissa, int dot, long start) =>
        (long)Read(mantissa, dot, start, 9) * 10 + Read(mantissa, dot, start + 9, 1) <= int.MaxValue;

    private static int Read(ReadOnlySpan<char> mantissa, int dot, long start, int length)
    {
        int value = 0;
        for (int i = 0; i < length; i++)
        {
            long index = start + i;
            if (dot >= 0 && index >= dot) index++;
            value = value * 10 + (index >= 0 && index < mantissa.Length ? mantissa[(int)index] - '0' : 0);
        }
        return value;
    }

    private static SqlJsonNumericDate Calendar(int year, int month, int day) =>
        year is >= 1 and <= 5_874_897 && month is >= 1 and <= 12 && day >= 1 && day <= Days(year, month)
            ? new(SqlJsonNumericDateKind.CalendarDate, year, month, day)
            : new(SqlJsonNumericDateKind.ConversionError);

    private static int Days(int year, int month) => month switch
    {
        2 => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) ? 29 : 28,
        4 or 6 or 9 or 11 => 30,
        _ => 31
    };
}
