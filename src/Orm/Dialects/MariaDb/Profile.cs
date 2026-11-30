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
            throw Invalid("lower_case_table_names", "0, 1 or 2");
        return new SqlProfile(DatabaseFamily.MariaDb, new(11, 8, 0), new(11, 9, 0), PlaceholderStyle.Named,
            Settings.Add("lower_case_table_names", lowerCaseTableNames.ToString(CultureInfo.InvariantCulture)))
            { Rules = MariaDbRules.Instance };
    }

    internal static DialectCapabilitySet ValidateSettings(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.MariaDb) throw Invalid("family", "MariaDb", profile);
        if (profile.Placeholders != PlaceholderStyle.Named) throw Invalid("placeholders", "Named", profile);
        if (profile.MinimumVersion is null || profile.MaximumExclusive is null ||
            profile.MinimumVersion < new Version(11, 8) || profile.MinimumVersion >= profile.MaximumExclusive ||
            profile.MaximumExclusive > new Version(11, 9, 0, 0))
            throw Invalid("version", "[11.8.0,11.9.0)", profile);
        // Transport mismatches are an unsupported command contract (ORM-C07).
        if (profile.Settings.GetValueOrDefault("command_transport") != "mysqlconnector.text")
            throw new KordaOrmException("KORM-DIALECT-001", "command_transport",
                "MariaDB 11.8 requires the mysqlconnector.text command transport.") { Profile = profile };
        foreach (var (name, required) in Settings)
            if (profile.Settings.GetValueOrDefault(name) != required) throw Invalid(name, required, profile);
        if (profile.Settings.GetValueOrDefault("lower_case_table_names") is not ("0" or "1" or "2"))
            throw Invalid("lower_case_table_names", "0, 1 or 2", profile);
        return ExpansionCatalog.Describe(profile);
    }

    private static KordaOrmException Invalid(string name, string required, SqlProfile? profile = null) =>
        new("KORM-DIALECT-003", "profile." + name, $"Profile setting '{name}' must be '{required}'.") { Profile = profile };
}
