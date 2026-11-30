namespace Korda.Orm;

internal static class SqliteTableFunctionWriter
{
    internal static void JsonTable(TableFunctionNode node, ISqlWriter w)
    {
        if (w.Profile.Family != DatabaseFamily.Sqlite || node.WithOrdinality)
            throw ExpansionSelect.Unsupported(w.Profile, "sqlite.json-table-source");
        if (node.Arguments.Length is not (1 or 2) || node.Columns.Length != 5)
            throw new KordaOrmException("KORM-QUERY-002", "JsonTableSource", "The SQLite document relation has an invalid signature.");
        string[] names = ["type", "id", "parent", "fullkey", "path"];
        bool renamed = !names.SequenceEqual(node.Columns.Select(c => c.Alias));
        if (renamed && node.Arguments.Any(a => !RecursiveSeriesWriter.Standalone(a)))
            throw ExpansionSelect.Unsupported(w.Profile, "sqlite.correlated-column-aliases");
        if (renamed)
        {
            w.Write("(SELECT ");
            for (int i = 0; i < names.Length; i++)
            {
                if (i != 0) w.Write(", ");
                w.Write(w.Quote(new([names[i]]))); w.Write(" AS "); w.Write(w.Quote(new([node.Columns[i].Alias])));
            }
            w.Write(" FROM ");
        }
        w.Write(node.Operation == TableFunctionKind.JsonEach ? "json_each(" : "json_tree(");
        w.Visit(node.Arguments[0], 0);
        if (node.Arguments.Length == 2) { w.Write(", "); w.Visit(node.Arguments[1], 0); }
        w.Write(renamed ? ")) AS " : ") AS ");
        w.Write(w.Quote(new([node.Alias])));
    }

}
