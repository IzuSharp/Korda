namespace Korda.Orm;

// SQL grammar for jOOQ 3.21.10 GenerateSeries, ArrayTable and WithOrdinalityTable
// at 3c58109e7ab69772de75e640852935ee7e284177. Columns are structural identifiers.
internal static class TableFunctionWriter
{
    internal static bool TryWrite(TableFunctionNode node, ISqlWriter writer)
    {
        if (node.Operation == TableFunctionKind.Named)
        {
            if (writer.Profile.Family != DatabaseFamily.PostgreSql)
                throw ExpansionSelect.Unsupported(writer.Profile, "relation.function-table");
            if (node.Routine is not { } routine || node.Name != routine.Name ||
                !DeclaredRoutineProfiles.Matches(writer.Profile, routine))
                throw ExpansionSelect.Unsupported(writer.Profile, "relation.function-table.declaration");
            writer.Write(writer.Quote(routine.Name));
            writer.Write("(");
            WriteArguments(node, writer);
            Alias(node, writer);
            return true;
        }
        if (node.Operation == TableFunctionKind.RowsFrom)
        {
            if (writer.Profile.Family != DatabaseFamily.PostgreSql) throw ExpansionSelect.Unsupported(writer.Profile, "relation.rows-from");
            if (node.Arguments.Any(a => a is not TableFunctionNode { Operation: TableFunctionKind.GenerateSeries or TableFunctionKind.Unnest, WithOrdinality: false }))
                throw ExpansionSelect.Unsupported(writer.Profile, "relation.rows-from.argument");
            writer.Write("ROWS FROM (");
            for (int i = 0; i < node.Arguments.Length; i++)
            {
                if (i != 0) writer.Write(", ");
                Call((TableFunctionNode)node.Arguments[i], writer);
            }
            writer.Write(")");
            Alias(node, writer);
            return true;
        }
        if (node.Operation is TableFunctionKind.JsonEach or TableFunctionKind.JsonTree)
        {
            SqliteTableFunctionWriter.JsonTable(node, writer);
            return true;
        }
        if (node.Operation is not (TableFunctionKind.GenerateSeries or TableFunctionKind.Unnest)) return false;
        int expected = node.Operation == TableFunctionKind.Unnest ? 1 : 2;
        if (node.Arguments.Length != expected && !(expected == 2 && node.Arguments.Length == 3) ||
            node.Columns.Length != (node.WithOrdinality ? 2 : 1) ||
            node.OrdinalityColumn != (node.WithOrdinality ? node.Columns[^1].Alias : null))
            throw new KordaOrmException("KORM-QUERY-002", "TableFunction", "The builtin arguments and columns disagree.");
        if (writer.Profile.Family != DatabaseFamily.PostgreSql && node.Operation == TableFunctionKind.GenerateSeries)
        {
            RecursiveSeriesWriter.Write(node, writer);
            return true;
        }
        if (writer.Profile.Family != DatabaseFamily.PostgreSql)
            throw ExpansionSelect.Unsupported(writer.Profile, node.Operation == TableFunctionKind.Unnest
                ? "array.sql-type" : "relation.generate-series.recursive");
        // PostgreSQL table function arguments are implicitly lateral. The query scope
        // validator controls access to siblings; the join writer owns the LATERAL keyword.
        Call(node, writer);
        Alias(node, writer);
        return true;
    }

    private static void Call(TableFunctionNode node, ISqlWriter writer)
    {
        writer.Write(node.Operation == TableFunctionKind.GenerateSeries ? "pg_catalog.generate_series(" : "pg_catalog.unnest(");
        WriteArguments(node, writer);
    }

    private static void WriteArguments(TableFunctionNode node, ISqlWriter writer)
    {
        for (int i = 0; i < node.Arguments.Length; i++)
        {
            if (i != 0) writer.Write(", ");
            writer.Visit(node.Arguments[i], 0);
        }
        writer.Write(")");
    }

    private static void Alias(TableFunctionNode node, ISqlWriter writer)
    {
        writer.Write(node.WithOrdinality ? " WITH ORDINALITY AS " : " AS ");
        writer.Write(writer.Quote(new([node.Alias])));
        writer.Write("(");
        for (int i = 0; i < node.Columns.Length; i++)
        {
            if (i != 0) writer.Write(", ");
            writer.Write(writer.Quote(new([node.Columns[i].Alias])));
        }
        writer.Write(")");
    }
}
