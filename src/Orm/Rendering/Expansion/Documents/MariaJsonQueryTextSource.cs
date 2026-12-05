namespace Korda.Orm;

// MariaDB cannot resolve an enclosing query column in a recursive CTE. Read the
// physical inputs inside it, and correlate only the final, serialized result.
internal sealed record MariaJsonQueryTextSource(
    string Table, string Alias, string? Payload, string? Path, string RowIdentifier, string SelectedRows, string ResultAlias)
{
    internal static MariaJsonQueryTextSource? Find(SqlNode document, SqlNode? path, string prefix, ISqlWriter writer)
    {
        var payload = document as ColumnNode;
        var selector = path as ColumnNode;
        if ((payload ?? selector) is not { } column) return null;
        if (writer is not RenderContext context || context.Scope.ReadTable(column.Relation) is not { } table)
            throw new KordaOrmException("KORM-DIALECT-001", "document.json-table-path.member-column-wrapper",
                "Serializing a document field on MariaDB requires a visible physical table.");
        string alias = writer.Identifier(context.Scope.Relation(column.Relation));
        string scopeName = "selected";
        while (scopeName.Equals(table.Name.Segments[^1], StringComparison.OrdinalIgnoreCase)) scopeName += "_";
        string source = prefix + "k";
        var outer = context.Scope.Relation(column.Relation).Segments[0];
        while (source.Equals(outer, StringComparison.OrdinalIgnoreCase)) source += "_";
        return new(writer.Identifier(table.Name), alias, payload is null ? null : writer.Identifier(payload.Name),
            selector is null ? null : writer.Identifier(selector.Name), source, scopeName, prefix + "f");
    }

    internal void Start(ISqlWriter writer)
    {
        string[] columns = new[] { Payload, Path }.OfType<string>().ToArray();
        string[] outer = columns.Select(c => Alias + "." + c).ToArray();
        string[] other = columns.Select(c => RowIdentifier + "." + c).ToArray();
        string order = string.Join(",", outer.Select(c => "BINARY " + c));
        // Break filesort prefix ties using full byte comparisons. Equal source
        // rows are interchangeable, including when their SQL fallbacks differ.
        string prior = "FALSE";
        for (int i = outer.Length - 1; i >= 0; i--)
            prior = "((BINARY " + other[i] + "<BINARY " + outer[i] + ") OR (" + other[i] + " IS NULL AND " +
                outer[i] + " IS NOT NULL) OR ((BINARY " + outer[i] + "<=>BINARY " + other[i] + ") AND " + prior + "))";
        string wide = string.Join(" OR ", outer.Select(c => "OCTET_LENGTH(" + c + ")>@@max_sort_length"));
        writer.Write("(WITH RECURSIVE " + SelectedRows + "(scope_id,original,selector,raw) AS (SELECT ROW_NUMBER() OVER(ORDER BY " +
            order + ",CASE WHEN " + wide + " THEN (SELECT COUNT(*) FROM " + Table + " AS " + RowIdentifier +
            " WHERE " + prior + ") ELSE 0 END)," + (Payload is null ? "NULL" : Alias + "." + Payload) + "," +
            (Path is null ? "NULL" : Alias + "." + Path) + ",");
        if (Payload is not null) writer.Write("CASE WHEN JSON_VALID(" + Alias + "." + Payload + ") THEN ");
    }

    internal void End(ISqlWriter writer)
    {
        if (Payload is not null) writer.Write(" END");
        writer.Write(" FROM " + Table + " AS " + Alias + ")");
    }

    internal void CheckDocument(ISqlWriter writer)
    {
        if (Payload is null) return;
        string doc = RowIdentifier + ".original";
        writer.Write(" WHEN JSON_VALID(" + doc + ")=0 THEN (SELECT invalid_doc.n FROM JSON_TABLE(" + doc +
            ",'$' COLUMNS(n INT EXISTS PATH '$')) AS invalid_doc) ");
    }

    internal void Match(ISqlWriter writer)
    {
        var tests = new List<string>();
        if (Payload is not null) tests.Add("BINARY " + RowIdentifier + ".original<=>BINARY " + Alias + "." + Payload);
        if (Path is not null) tests.Add("BINARY " + RowIdentifier + ".selector<=>BINARY " + Alias + "." + Path);
        writer.Write(" JOIN " + SelectedRows + " AS " + RowIdentifier + " ON " + RowIdentifier + ".scope_id=" + ResultAlias + ".scope_id WHERE " +
            string.Join(" AND ", tests) + " LIMIT 1");
    }
}
