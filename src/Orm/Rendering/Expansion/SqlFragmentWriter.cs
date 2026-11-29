namespace Korda.Orm;

internal static class SqlFragmentWriter
{
    internal static void Write(SqlFragmentNode node, ISqlWriter writer)
    {
        if (node.Profile != writer.Profile)
            throw new KordaOrmException("KORM-DIALECT-001", "Sql.Fragment", "A declared SQL fragment requires its exact profile.") { Profile = writer.Profile };
        writer.Write("(");
        for (int i = 0; i < node.Slots.Length; i++)
        {
            writer.Write(node.TextSegments[i]);
            writer.Visit(node.Children[node.Slots[i]], int.MaxValue);
        }
        writer.Write(node.TextSegments[^1]);
        writer.Write(")");
    }
}
