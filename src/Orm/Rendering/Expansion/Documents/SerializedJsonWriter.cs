namespace Korda.Orm;

// SQL/JSON serializes binary results as UTF-8, independent of the database's storage encoding.
internal static class SerializedJsonWriter
{
    internal static bool NeedsGroup(SelectNode select) =>
        select.Projection.Any(item => ContainsGroup(item.Expression)) || select.OrderBy.Any(sort => ContainsGroup(sort.Expression)) ||
        select.Distinct.Keys.Any(ContainsGroup) || select.Having is { } having && ContainsGroup(having);

    internal static bool ContainsGroup(SqlNode node) =>
        node is not QueryNode && (node is CastNode { SerializeJsonAsUtf8: true } cast &&
            (QueryExpressions.ContainsWindow(cast.Value) || QueryExpressions.ContainsAggregate(cast.Value)) ||
            QueryExpressions.Children(node).Any(ContainsGroup));

    internal static void Write(SqlNode value, ISqlWriter writer)
    {
        if (writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            writer.Write("CAST(CONVERT(");
            writer.Visit(value, 0);
            writer.Write(" USING utf8mb4) AS BINARY)");
            return;
        }
        if (writer.Profile.Family != DatabaseFamily.Sqlite)
            throw ExpansionSelect.Unsupported(writer.Profile, "json.returning.binary");
        // CAST(TEXT AS BLOB) exposes SQLite's storage encoding. Read each UTF-16
        // scalar once, including surrogate pairs, and emit its UTF-8 octets.
        var names = new ExpansionNames(value);
        string input = writer.Quote(new([names.Take("json_utf_input")]));
        string chars = writer.Quote(new([names.Take("json_utf_chars")]));
        const string next = "i+CASE WHEN cp>65535 THEN 4 ELSE 2 END";
        const string utf8 = "hex(CAST('A' AS BLOB))='41'";
        writer.Write("(WITH RECURSIVE " + input + "(v) AS MATERIALIZED (SELECT CAST(");
        writer.Visit(value, 0);
        writer.Write(" AS BLOB)), " + chars + "(i,cp) AS (SELECT 1,unicode(CAST(substr(v,1,4) AS TEXT)) FROM " +
            input + " WHERE length(v)>0 AND NOT (" + utf8 + ") UNION ALL SELECT " + next +
            ",unicode(CAST(substr(v," + next + ",4) AS TEXT)) FROM " + chars + " CROSS JOIN " + input +
            " WHERE " + next + "<=length(v)) SELECT CASE WHEN v IS NULL OR " + utf8 + " THEN v ELSE unhex((SELECT " +
            "group_concat(CASE WHEN cp<128 THEN printf('%02X',cp) WHEN cp<2048 THEN printf('%02X%02X',192|(cp>>6),128|(cp&63)) " +
            "WHEN cp<65536 THEN printf('%02X%02X%02X',224|(cp>>12),128|((cp>>6)&63),128|(cp&63)) ELSE " +
            "printf('%02X%02X%02X%02X',240|(cp>>18),128|((cp>>12)&63),128|((cp>>6)&63),128|(cp&63)) END,'' ORDER BY i) " +
            "FROM " + chars + ")) END FROM " + input + ")");
    }
}
