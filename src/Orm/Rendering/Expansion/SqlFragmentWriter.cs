namespace Korda.Orm;

internal static class SqlFragmentWriter
{
    internal static void Write(SqlFragmentNode node, ISqlWriter writer)
    {
        WriteBody(node, writer, parenthesize: true);
    }

    internal static void WriteTable(SqlFragmentTableNode table, ISqlWriter writer)
    {
        WriteBody(table.Fragment, writer, parenthesize: false);
        writer.Write(" AS ");
        writer.Write(writer.Quote(new SqlName([table.Alias])));
    }

    private static void WriteBody(SqlFragmentNode node, ISqlWriter writer, bool parenthesize)
    {
        if (node.Profile != writer.Profile)
            throw new KordaOrmException("KORM-DIALECT-001", "Sql.Fragment", "A declared SQL fragment requires its exact profile.") { Profile = writer.Profile };
        if (parenthesize) writer.Write("(");
        for (int i = 0; i < node.Slots.Length; i++)
        {
            writer.Write(node.TextSegments[i]);
            writer.Visit(node.Children[node.Slots[i]], int.MaxValue);
        }
        writer.Write(node.TextSegments[^1]);
        if (parenthesize) writer.Write(")");
    }
}
