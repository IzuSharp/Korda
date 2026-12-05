namespace Korda.Orm;

internal sealed class MySqlWriter : IDialectRules
{
    internal static readonly MySqlWriter Instance = new();

    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => MySqlCapabilityTable.Resolve(profile);

    public SqlNode Lower(SqlNode root, SqlProfile profile) =>
        new MySqlLowering(profile).Visit(NestedLowering.Lower(root, profile));

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        MySqlTypeNames.Validate(node, writer.Profile);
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
}
