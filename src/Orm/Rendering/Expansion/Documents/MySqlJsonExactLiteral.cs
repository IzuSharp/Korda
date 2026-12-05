using System.Globalization;
using System.Text.Json;

namespace Korda.Orm;

internal static class MySqlJsonExactLiteral
{
    internal static bool Proves(SqlNode document, SqlNode selector, bool integer, bool query)
    {
        var steps = selector is LiteralNode { Value: TypedLiteral.TextValue path }
            ? SqliteJsonSequenceWriter.Parse(path.Value, out _) : null;
        return SqliteJsonLiteralInput.Proves(document, steps ?? [], dynamicPath: steps is null, item =>
        {
            if (item.ValueKind != JsonValueKind.Number)
                return item.ValueKind is JsonValueKind.True or JsonValueKind.False ||
                    query && item.ValueKind == JsonValueKind.String && !item.GetString()!.Contains('\0');
            if (!SqliteJsonLiteralInput.Number(item)) return false;

            var raw = item.GetRawText().AsSpan().TrimStart('-');
            int marker = raw.IndexOfAny('e', 'E');
            int exponent = marker < 0 ? 0 : int.Parse(raw[(marker + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            var coefficient = marker < 0 ? raw : raw[..marker];
            int point = coefficient.IndexOf('.');
            int fraction = point < 0 ? 0 : coefficient.Length - point - 1;
            var digits = coefficient.ToString().Replace(".", "", StringComparison.Ordinal).AsSpan().TrimStart('0');
            if (digits.IsEmpty) return true;
            int significant = digits.TrimEnd('0').Length;
            long shift = (long)exponent - fraction + digits.Length - significant;
            int scale = integer ? 0 : 28;
            return shift >= -scale && significant + shift <= 65 - scale;
        });
    }

    // The selector preserves the raw digits before MySQL can round through binary64.
    // Reposition the decimal point before the DECIMAL cast so long coefficients with
    // opposing exponents also survive MariaDB's fixed-precision conversion.
    internal static string DecimalText(string prefix)
    {
        string digits = prefix + "s.sig";
        string whole = "(" + prefix + "s.dot_pos+" + prefix + "s.exp10+1)";
        return "CONCAT(IF(" + prefix + "s.neg,'-',''),CASE WHEN " + digits + "='' THEN '0' WHEN " +
            whole + "<=0 THEN CONCAT('0.',REPEAT('0',-" + whole + ")," + digits + ") WHEN " +
            whole + ">=CHAR_LENGTH(" + digits + ") THEN RPAD(" + digits + "," + whole + ",'0') ELSE INSERT(" +
            digits + "," + whole + "+1,0,'.') END)";
    }
}
