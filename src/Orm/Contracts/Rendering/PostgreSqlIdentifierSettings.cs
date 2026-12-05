using System.Globalization;

namespace Korda.Orm;

internal static class PostgreSqlIdentifierSettings
{
    internal const string Length = "max_identifier_length";
    internal const string Encoding = "server_encoding";

    internal static bool ValidLength(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var length) &&
        length > 0 && value == length.ToString(CultureInfo.InvariantCulture);

    // Canonical backend encodings returned by PostgreSQL 18 server_encoding.
    // Client-only encodings and aliases cannot describe a database.
    internal static bool ValidEncoding(string value) => value is
        "SQL_ASCII" or "EUC_JP" or "EUC_CN" or "EUC_KR" or "EUC_TW" or "EUC_JIS_2004" or "UTF8" or "MULE_INTERNAL" or
        "LATIN1" or "LATIN2" or "LATIN3" or "LATIN4" or "LATIN5" or "LATIN6" or "LATIN7" or "LATIN8" or "LATIN9" or "LATIN10" or
        "WIN866" or "WIN874" or "WIN1250" or "WIN1251" or "WIN1252" or "WIN1253" or "WIN1254" or "WIN1255" or
        "WIN1256" or "WIN1257" or "WIN1258" or "KOI8R" or "KOI8U" or "ISO_8859_5" or "ISO_8859_6" or "ISO_8859_7" or "ISO_8859_8";

    internal static bool HasCompleteFacts(SqlProfile profile) =>
        profile.Settings.ContainsKey(Length) == profile.Settings.ContainsKey(Encoding);

    internal static SqlProfile Measured(SqlProfile standard, int limit, string encoding) =>
        limit == 63 && encoding == "UTF8" ? standard : standard with
        {
            Settings = standard.Settings.Add(Length, limit.ToString(CultureInfo.InvariantCulture)).Add(Encoding, encoding)
        };
}
