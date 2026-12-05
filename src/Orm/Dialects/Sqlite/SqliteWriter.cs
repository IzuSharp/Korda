namespace Korda.Orm;

// jOOQ 3.21.10, DefaultBinding, commit 3c58109e7ab69772de75e640852935ee7e284177 (Apache-2.0).
// The common writer owns SELECT, set, CTE, sort and mutation grammar on the checked tree.
internal sealed class SqliteWriter : IDialectRules
{
    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => SqliteCapabilityTable.Resolve(profile);

    public SqlNode Lower(SqlNode root, SqlProfile profile) =>
        SqliteLowering.Lower(NestedLowering.Lower(root, profile), profile);

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        switch (node)
        {
            case ParameterNode { Type.Id.Value: "timetz" } or ColumnNode { Type.Id.Value: "timetz" }:
                throw new KordaOrmException("KORM-DIALECT-001", "Sqlite.Type", "SQLite has no offset-preserving time codec.")
                    { Profile = writer.Profile, ExpressionPath = node.Kind.ToString() };
            case LiteralNode literal when SqliteLiteralWriter.Write(literal, writer):
                return;
            case TruthNode truth:
                writer.Write(truth.Value switch { true => "1", false => "0", null => "NULL" });
                return;
            default:
                writer.VisitCore(node, parentPrecedence);
                return;
        }
    }
}
