using Korda.Orm;

internal sealed class Rules : IDialectRules
{
    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => ExpansionCatalog.Describe(profile);
    public SqlNode Lower(SqlNode root, SqlProfile profile) => NestedLowering.Lower(root,profile);
    public void Write(SqlNode node, ISqlWriter writer, int precedence) => writer.VisitCore(node,precedence);
}
