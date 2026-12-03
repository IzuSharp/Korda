namespace Korda.Orm;

internal sealed class MySqlRules : IDialectRules
{
    internal static readonly MySqlRules Instance = new();

    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile)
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

    public SqlNode Lower(SqlNode root, SqlProfile profile) => NestedLowering.Lower(root, profile);

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        var type = SqlSemanticBuilder.RelationalFieldType(node);
        if (type is not null && (type.Id.Value.StartsWith("pg.", StringComparison.Ordinal) ||
            type.Id.Value.StartsWith("postgresql.", StringComparison.Ordinal) || type.Id.Value == "array" ||
            type.Facets.Domain is not null))
            throw new KordaOrmException("KORM-DIALECT-001", "mysql.type",
                $"MySQL cannot preserve SQL type '{type.Id.Value}'.") { Profile = writer.Profile };
        if (node is CastNode { ValuesParameterType: false, SerializeJsonResult: false } cast && SqlTypeSpellings.Cast(cast.ResultType, DatabaseFamily.MySql) is null)
            throw new KordaOrmException("KORM-DIALECT-001", "mysql.cast",
                $"MySQL has no CAST target for '{cast.ResultType.Id.Value}'.") { Profile = writer.Profile };
        if (node is ParameterNode { Type.Id.Value: "json" })
        {
            // MySqlConnector text transport sends the JSON payload as a string literal, including a bare NULL.
            writer.Write("CAST(");
            writer.VisitCore(node, 0);
            writer.Write(" AS JSON)");
            return;
        }
        if (node is LiteralNode literal && MySqlLiteralWriter.Write(literal, writer)) return;
        writer.VisitCore(node, parentPrecedence);
    }

    private static KordaOrmException Setting(SqlProfile profile, string key) =>
        new("KORM-DIALECT-003", key, $"Invalid MySQL profile setting '{key}'.") { Profile = profile };
}
