using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

/// <summary>Builds the MariaDB 11.8 rendering profile for the MySqlConnector text protocol.</summary>
public static class MariaDbProfile
{
    private static readonly ImmutableDictionary<string, string> Settings = new Dictionary<string, string>
    {
        ["NO_BACKSLASH_ESCAPES"] = "on",
        ["ONLY_FULL_GROUP_BY"] = "on",
        ["STRICT_TRANS_TABLES"] = "on",
        ["EMPTY_STRING_IS_NULL"] = "off",
        ["HIGH_NOT_PRECEDENCE"] = "off",
        ["SIMULTANEOUS_ASSIGNMENT"] = "off",
        ["ORACLE"] = "off",
        ["character_set_connection"] = "utf8mb4",
        ["command_transport"] = "mysqlconnector.text",
        ["time_zone"] = "+00:00",
        ["max_parameters"] = "65535",
        ["rules_version"] = ExpansionCatalog.RulesVersion
    }.ToImmutableDictionary(StringComparer.Ordinal);

    /// <summary>Creates the profile with the server's observed lower_case_table_names value (0, 1 or 2).</summary>
    public static SqlProfile Create(int lowerCaseTableNames = 0)
    {
        if (lowerCaseTableNames is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(lowerCaseTableNames));
        return new SqlProfile(DatabaseFamily.MariaDb, new(11, 8, 0), new(11, 9, 0), PlaceholderStyle.Named,
            Settings.Add("lower_case_table_names", lowerCaseTableNames.ToString(CultureInfo.InvariantCulture)))
            { Rules = MariaDbRules.Instance };
    }

    internal static DialectCapabilitySet ValidateSettings(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.MariaDb)
            throw new KordaOrmException("KORM-DIALECT-003", "profile.family", "Profile setting 'family' must be 'MariaDb'.") { Profile = profile };
        return ExpansionCatalog.Describe(profile);
    }
}
