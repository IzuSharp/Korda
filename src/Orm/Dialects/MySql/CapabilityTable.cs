namespace Korda.Orm;

internal static class MySqlCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.MySql ||
            profile.Settings.GetValueOrDefault("command_transport") != "mysqlconnector.text")
            throw new KordaOrmException("KORM-DIALECT-001", "mysql.transport",
                "The MySQL rules require the MySQL family and MySqlConnector text transport.") { Profile = profile };
        foreach (var (key, expected) in MySqlProfile.Settings)
            if (profile.Settings.GetValueOrDefault(key) != expected)
                throw Setting(profile, key);
        if (profile.Settings.GetValueOrDefault("lower_case_table_names") is not ("0" or "1" or "2"))
            throw Setting(profile, "lower_case_table_names");
        return ExpansionCatalog.Describe(profile);
    }

    private static KordaOrmException Setting(SqlProfile profile, string key) =>
        new("KORM-DIALECT-003", key, $"Invalid MySQL profile setting '{key}'.") { Profile = profile };
}
