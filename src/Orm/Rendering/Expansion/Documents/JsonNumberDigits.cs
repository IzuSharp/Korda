using System.Globalization;
using System.Numerics;

namespace Korda.Orm;

internal static class JsonNumberDigits
{
    internal const string NumberPattern = "^[[:space:]]*[+-]?([0-9]+([.][0-9]*)?|[.][0-9]+)([eE][+-]?[0-9]+)?[[:space:]]*$";

    // Halfway between Double.MaxValue and 2^1024, rounding to nearest overflows at this exact integer.
    private static readonly string DoubleOverflowBoundary = (((BigInteger.One << 54) - 1) << 970).ToString(CultureInfo.InvariantCulture);

    internal static string OverflowsDouble(string prefix)
    {
        string exponent = $"({prefix}s.dot_pos+{prefix}s.exp10)";
        return $"({prefix}s.sig<>'' AND ({exponent}>308 OR " +
            $"({exponent}=308 AND BINARY RPAD({prefix}s.sig,309,'0')>=BINARY '{DoubleOverflowBoundary}')))";
    }

    internal static void WriteRoundedDecimal(JsonNumberTarget target, string prefix, ISqlWriter writer)
    {
        // DECIMAL(65,0) truncates the mantissa before applying a large opposing exponent.
        // Keep all target digits and one rounding digit, then normalize the short coefficient before conversion.
        int integerDigits = target.Precision - target.Scale;
        string highest = (integerDigits - 1).ToString(CultureInfo.InvariantCulture);
        string lowest = (-target.Scale - 1).ToString(CultureInfo.InvariantCulture);
        string overflowExponent = integerDigits.ToString(CultureInfo.InvariantCulture);
        string scale = target.Scale.ToString(CultureInfo.InvariantCulture);
        Write(prefix, target.Precision + 1, writer);
        // MySQL parses an unquoted scientific JSON number through binary64.
        // Its decimal reader takes an exact scientific string as well.
        bool quote = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write(" CROSS JOIN JSON_TABLE(" + (quote ? "JSON_QUOTE(" : "") +
            $"CASE WHEN JSON_TYPE({prefix}j.v)='BOOLEAN' THEN {prefix}j.v WHEN {prefix}s.sig IS NULL THEN 'null'" +
            $" WHEN {prefix}s.sig='' OR {prefix}s.dot_pos+{prefix}s.exp10 < " + lowest + $" THEN '0' WHEN {prefix}s.dot_pos+{prefix}s.exp10 > " + highest + " THEN '1e" + overflowExponent + "'" +
            $" ELSE CONCAT(IF({prefix}s.neg,'-',''),LEFT({prefix}s.sig,1),'.',COALESCE(NULLIF(SUBSTRING({prefix}s.sig,2),''),'0')," +
            $"'e',{prefix}s.dot_pos+{prefix}s.exp10) END" + (quote ? ")" : "") +
            ", '$' COLUMNS(n DECIMAL(65," + scale + $") PATH '$' NULL ON ERROR)) AS {prefix}k");
    }

    // Retain the digits needed by the target, the decimal point's position and its signed exponent.
    internal static void Write(string prefix, int count, ISqlWriter writer, string? condition = null, bool trackTrailingDigits = false)
    {
        string retained = count.ToString(CultureInfo.InvariantCulture);
        string mantissa = $"REGEXP_SUBSTR({prefix}j.t,'[0-9.]+')";
        string digits = "REPLACE(" + mantissa + ",'.','')";
        string exponent = $"REGEXP_SUBSTR({prefix}j.t,'[eE][+-]?[0-9]+')";
        string exponentDigits = "TRIM(LEADING '0' FROM REGEXP_SUBSTR(" + exponent + ",'[0-9]+'))";
        // Clip exponent digits before the cast. Any 11-digit magnitude exceeds the largest possible document length.
        writer.Write(" CROSS JOIN JSON_TABLE(CASE WHEN ");
        if (condition is not null) writer.Write(condition + " AND ");
        string matches = writer.Profile.Family == DatabaseFamily.MySql
            ? $"REGEXP_LIKE({prefix}j.t,'{NumberPattern}','c')"
            : $"BINARY {prefix}j.t REGEXP BINARY '{NumberPattern}'";
        string kinds = trackTrailingDigits ? "'INTEGER','UNSIGNED INTEGER','DECIMAL','DOUBLE','STRING'" : "'INTEGER','DOUBLE','STRING'";
        writer.Write($"JSON_TYPE({prefix}j.v) IN ({kinds}) AND {matches} THEN JSON_ARRAY(" +
            "LEFT(TRIM(LEADING '0' FROM " + digits + ")," + retained + "),CHAR_LENGTH(COALESCE(REGEXP_SUBSTR(" + mantissa + ",'^[0-9]+'),''))" +
            "-CHAR_LENGTH(COALESCE(REGEXP_SUBSTR(" + digits + ",'^0+'),''))-1," +
            "IF(" + exponent + " LIKE 'e-%' OR " + exponent + " LIKE 'E-%',-1,1)" +
            "*CAST(COALESCE(NULLIF(LEFT(" + exponentDigits + ",11),''),'0') AS SIGNED)," +
            $"{prefix}j.t REGEXP '^[[:space:]]*-'");
        if (trackTrailingDigits)
            writer.Write(",CHAR_LENGTH(TRIM(TRAILING '0' FROM TRIM(LEADING '0' FROM " + digits + ")))>" + retained);
        writer.Write(") ELSE '[]' END, '$' COLUMNS(sig VARCHAR(" + retained + ") PATH '$[0]'," +
            $" dot_pos BIGINT PATH '$[1]', exp10 BIGINT PATH '$[2]', neg INT PATH '$[3]'" +
            (trackTrailingDigits ? ",more INT PATH '$[4]'" : "") + $")) AS {prefix}s");
    }
}
