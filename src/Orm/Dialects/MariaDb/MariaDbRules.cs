namespace Korda.Orm;

// The shared visitor implements the jOOQ 3.21.10 SelectQueryImpl, InsertQueryImpl and
// Multiset adaptations. Dispatch back through VisitCore preserves its operation-local scope.
internal sealed class MariaDbRules : IDialectRules
{
    internal static readonly MariaDbRules Instance = new();

    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => MariaDbProfile.ValidateSettings(profile);

    public SqlNode Lower(SqlNode root, SqlProfile profile) => NestedLowering.Lower(root, profile);

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        var type = SqlSemanticBuilder.RelationalFieldType(node);
        if (type is not null && (type.Id.Value.StartsWith("pg.", StringComparison.Ordinal) ||
            type.Id.Value.StartsWith("postgresql.", StringComparison.Ordinal) ||
            type.Id.Value is "array" or "timetz" || type.Facets.Domain is not null))
            throw new KordaOrmException("KORM-DIALECT-001", "mariadb.type",
                $"MariaDB cannot preserve SQL type '{type.Id.Value}'.") { Profile = writer.Profile };
        if (node is CastNode { ValuesParameterType: false, SerializeJsonResult: false } cast && SqlTypeSpellings.Cast(cast.ResultType, DatabaseFamily.MariaDb) is null)
            throw new KordaOrmException("KORM-DIALECT-001", "mariadb.cast",
                $"MariaDB has no CAST target for '{cast.ResultType.Id.Value}'.") { Profile = writer.Profile };
        if (node is LiteralNode literal && MariaDbLiteralWriter.TryWrite(literal, writer)) return;
        writer.VisitCore(node, parentPrecedence);
    }
}
