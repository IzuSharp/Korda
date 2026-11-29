namespace Korda.Orm;

internal static class TableIndexWriter
{
    internal static void Write(TableNode table, ISqlWriter writer)
    {
        if (writer.Profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb))
            throw ExpansionSelect.Unsupported(writer.Profile, "table.index-hint");
        writer.Visit(table with { IndexHints = [] }, 0);
        foreach (var hint in table.IndexHints)
        {
            writer.Write(hint.Kind switch
            {
                IndexHintKind.Ignore => " IGNORE INDEX", IndexHintKind.Force => " FORCE INDEX", IndexHintKind.Use => " USE INDEX",
                _ => throw ExpansionSelect.Unsupported(writer.Profile, "table.index-hint.kind")
            });
            writer.Write(hint.Scope switch
            {
                IndexHintScope.General => " (", IndexHintScope.Join => " FOR JOIN (", IndexHintScope.GroupBy => " FOR GROUP BY (",
                IndexHintScope.OrderBy => " FOR ORDER BY (", _ => throw ExpansionSelect.Unsupported(writer.Profile, "table.index-hint.scope")
            });
            for (int i = 0; i < hint.Indexes.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                writer.Write(writer.Identifier(hint.Indexes[i]));
            }
            writer.Write(")");
        }
    }
}
