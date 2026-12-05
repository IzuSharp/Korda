namespace Korda.Orm;

// The shared visitor implements the jOOQ 3.21.10 SelectQueryImpl, InsertQueryImpl and
// Multiset adaptations. Dispatch back through VisitCore preserves its operation-local scope.
internal sealed class MariaDbWriter : IDialectRules
{
    internal static readonly MariaDbWriter Instance = new();

    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => MariaDbCapabilityTable.Resolve(profile);

    public SqlNode Lower(SqlNode root, SqlProfile profile) =>
        new MariaDbLowering(profile).Visit(NestedLowering.Lower(root, profile));

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        MariaDbTypeNames.Validate(node, writer.Profile);
        if (node is LiteralNode literal && MariaDbLiteralWriter.TryWrite(literal, writer)) return;
        writer.VisitCore(node, parentPrecedence);
    }
}
