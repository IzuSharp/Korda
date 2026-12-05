using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

/// <summary>Creates the MySQL 8.4 SQL profile for a connection configured with the required SQL modes.</summary>
public static class MySqlProfile
{
    internal static readonly ImmutableDictionary<string, string> Settings =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["rules_version"] = ExpansionCatalog.RulesVersion,
            ["max_parameters"] = "65535",
            ["command_transport"] = "mysqlconnector.text",
            ["character_set_connection"] = "utf8mb4",
            ["time_zone"] = "+00:00",
            ["NO_BACKSLASH_ESCAPES"] = "on",
            ["ONLY_FULL_GROUP_BY"] = "on",
            ["STRICT_TRANS_TABLES"] = "on",
            ["HIGH_NOT_PRECEDENCE"] = "off"
        }.ToImmutableDictionary(StringComparer.Ordinal);

    /// <summary>Creates a driver-free profile using the server's observed lower_case_table_names setting.</summary>
    public static SqlProfile Create(int lowerCaseTableNames)
    {
        if (lowerCaseTableNames is < 0 or > 2)
            throw new KordaOrmException("KORM-DIALECT-003", "lower_case_table_names",
                "Profile setting 'lower_case_table_names' must be '0, 1 or 2'.") { ExpressionPath = "Profile.Settings.lower_case_table_names" };
        return new(DatabaseFamily.MySql, new(8, 4, 0), new(8, 5, 0), PlaceholderStyle.Named,
            Settings.Add("lower_case_table_names", lowerCaseTableNames.ToString(CultureInfo.InvariantCulture)))
            { Rules = MySqlWriter.Instance };
    }
}
