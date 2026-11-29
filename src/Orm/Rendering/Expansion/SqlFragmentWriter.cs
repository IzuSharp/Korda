namespace Korda.Orm;

internal static class SqlFragmentWriter
{
    internal static void Write(SqlFragmentNode node, ISqlWriter writer)
    {
        ValidateProfiles(node, writer.Profile);
        WriteBody(node, writer, parenthesize: true);
    }

    internal static void WriteParts(SqlPartListNode list, ISqlWriter writer)
    {
        bool separator = false;
        foreach (var part in list.Parts)
        {
            if (part is SqlPartListNode { Parts.IsEmpty: true }) continue;
            if (separator) writer.Write(", ");
            writer.Visit(part, int.MaxValue);
            separator = true;
        }
    }

    internal static void WriteComplete(SqlFragmentNode fragment, ISqlWriter writer)
    {
        ValidateProfiles(fragment, writer.Profile);
        WriteBody(fragment, writer, parenthesize: false);
    }

    internal static void WriteQuery(SqlFragmentQueryNode query, ISqlWriter writer)
    {
        ValidateProfiles(query, writer.Profile);
        WriteBody(query.Fragment, writer, parenthesize: false);
    }

    internal static void ValidateProfiles(SqlNode node, SqlProfile profile)
    {
        if (node is SqlFragmentNode fragment && fragment.Profile != profile)
            throw new KordaOrmException("KORM-DIALECT-001", "Sql.Fragment", "A declared SQL fragment requires its exact profile.")
                { Profile = profile };
        foreach (var child in QueryExpressions.Children(node)) ValidateProfiles(child, profile);
    }

    internal static void WriteTable(SqlFragmentTableNode table, ISqlWriter writer)
    {
        ValidateProfiles(table, writer.Profile);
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
        if (node.EndsWithLineComment) writer.Write("\n");
        if (parenthesize) writer.Write(")");
    }
}
