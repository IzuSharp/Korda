namespace Korda.Orm;

internal sealed class MySqlLowering(SqlProfile profile) : SqlTreeRewriter
{
    protected override SqlNode RewriteNode(SqlNode node)
    {
        if (node is ColumnNode or ParameterNode)
            MySqlTypeNames.Validate(node, profile);
        return Children(node);
    }

    internal static void ValidateSettings(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.MySql ||
            profile.Settings.GetValueOrDefault("command_transport") != "mysqlconnector.text")
            throw Unsupported(profile, "mysql.transport", "mysqlconnector.text", "Profile.Settings.command_transport");
        foreach (var (key, expected) in MySqlProfile.Settings)
            if (profile.Settings.GetValueOrDefault(key) != expected)
                throw Setting(profile, key, expected);
        if (profile.Settings.GetValueOrDefault("lower_case_table_names") is not ("0" or "1" or "2"))
            throw Setting(profile, "lower_case_table_names", "0, 1 or 2");
    }

    private static KordaOrmException Setting(SqlProfile profile, string key, string required) =>
        new("KORM-DIALECT-003", key, $"Profile setting '{key}' must be '{required}'.") { Profile = profile, ExpressionPath = "Profile.Settings." + key };

    internal static KordaOrmException Unsupported(SqlProfile profile, string operation, string feature, string path) =>
        new("KORM-DIALECT-001", operation, $"Feature '{feature}' is not supported by profile '{profile.Family}'.")
            { Profile = profile, ExpressionPath = path };
}
