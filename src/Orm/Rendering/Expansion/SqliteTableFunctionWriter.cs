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
        if (renamed && node.Arguments.Any(a => !Standalone(a)))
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

    // SQLite 3.45 has recursive CTEs in the engine. The separate materialized
    // bound row evaluates its expressions exactly once and keeps the stopping test strict at Int32.MaxValue.
    internal static void Series(TableFunctionNode node, ISqlWriter w)
    {
        if (node.Arguments.Length != 2 || node.Arguments.Any(a => !Standalone(a)))
            throw ExpansionSelect.Unsupported(w.Profile, "relation.generate-series.recursive");
        w.Write("(WITH RECURSIVE bounds(lo, hi) AS MATERIALIZED (SELECT ");
        w.Visit(node.Arguments[0], 0); w.Write(", "); w.Visit(node.Arguments[1], 0);
        w.Write("), stream(v, n) AS (SELECT lo, 1 FROM bounds WHERE lo <= hi UNION ALL ");
        w.Write("SELECT v + 1, n + 1 FROM stream, bounds WHERE v < hi) SELECT v AS ");
        w.Write(w.Quote(new([node.Columns[0].Alias])));
        if (node.WithOrdinality) { w.Write(", n AS "); w.Write(w.Quote(new([node.Columns[^1].Alias]))); }
        w.Write(" FROM stream) AS "); w.Write(w.Quote(new([node.Alias])));
    }

    // Derived-table aliases cannot introduce a lateral reference in SQLite. The
    // guarded forms have no free table names that could collide with internal CTE names.
    private static bool Standalone(SqlNode node) => node switch
    {
        ParameterNode or LiteralNode => true,
        ArithmeticNode arithmetic => QueryExpressions.Children(arithmetic).All(Standalone),
        CastNode cast => Standalone(cast.Value),
        _ => false
    };
}
