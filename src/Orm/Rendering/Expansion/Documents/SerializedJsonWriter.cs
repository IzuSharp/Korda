namespace Korda.Orm;

// SQL/JSON serializes binary results as UTF-8, independent of the database's storage encoding.
internal static class SerializedJsonWriter
{
    internal static bool NeedsGroup(SelectNode select, DatabaseFamily family) =>
        family != DatabaseFamily.PostgreSql &&
        (select.Projection.Any(item => ContainsGroup(item.Expression, family)) ||
         select.OrderBy.Any(sort => ContainsGroup(sort.Expression, family)) ||
         select.Distinct.Keys.Any(key => ContainsGroup(key, family)) ||
         select.Having is { } having && ContainsGroup(having, family));

    internal static bool ContainsGroup(SqlNode node, DatabaseFamily family) =>
        node is not QueryNode && !ProductSqlWriter.IsPhysicalPart(node) && (node is CastNode { SerializeJsonResult: true } cast &&
            (family == DatabaseFamily.Sqlite || JsonConstructorResult.CharacterLimit(cast.ResultType) is not null) &&
            (QueryExpressions.ContainsWindow(cast.Value) || QueryExpressions.ContainsAggregate(cast.Value)) ||
            QueryExpressions.Children(node).Any(child => ContainsGroup(child, family)));

    internal static void Write(CastNode cast, ISqlWriter writer)
    {
        var value = cast.Value;
        if (JsonConstructorResult.CharacterLimit(cast.ResultType) is int length)
        {
            WriteBoundedText(value, length, writer);
            return;
        }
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
            "group_concat(" + Utf8Hex("cp") + ",'' ORDER BY i) " +
            "FROM " + chars + ")) END FROM " + input + ")");
    }

    internal static string Utf8Hex(string codePoint) => $$"""
        CASE WHEN {{codePoint}}<128 THEN printf('%02X',{{codePoint}})
          WHEN {{codePoint}}<2048 THEN printf('%02X%02X',192|({{codePoint}}>>6),128|({{codePoint}}&63))
          WHEN {{codePoint}}<65536 THEN printf('%02X%02X%02X',224|({{codePoint}}>>12),128|(({{codePoint}}>>6)&63),128|({{codePoint}}&63))
          ELSE printf('%02X%02X%02X%02X',240|({{codePoint}}>>18),128|(({{codePoint}}>>12)&63),128|(({{codePoint}}>>6)&63),128|({{codePoint}}&63)) END
        """;

    private static void WriteBoundedText(SqlNode value, int size, ISqlWriter writer)
    {
        string limit = size.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string table = writer.Quote(new([new ExpansionNames(value).Take("json_width")]));
        if (writer.Profile.Family == DatabaseFamily.Sqlite)
        {
            writer.Write("(WITH " + table + "(v) AS MATERIALIZED (SELECT ");
            writer.Visit(value, 0);
            writer.Write(") SELECT CASE WHEN length(v)>" + limit +
                " THEN json_extract('[]','KORDA-JSON-RETURNING-WIDTH') ELSE v END FROM " + table + ")");
            return;
        }
        writer.Write("(SELECT CASE WHEN CHAR_LENGTH(CONVERT(v USING utf8mb4))>" + limit +
            " THEN (SELECT 1 FROM (SELECT 1 UNION ALL SELECT 2) AS json_width_error) ELSE CONVERT(v USING utf8mb4) END FROM ");
        if (writer.Profile.Family == DatabaseFamily.MySql)
        {
            // JSON_TABLE rejects subquery-valued arguments on MySQL. A nonmergeable
            // correlated projection preserves the original document and visits it once.
            writer.Write("(SELECT ");
            writer.Visit(value, 0);
            writer.Write(" AS v LIMIT 18446744073709551615) AS " + table + ")");
            return;
        }
        // MariaDB lets JSON_TABLE take an outer column. A JSON column carries
        // the document's serialization without allocating a quoted wrapper.
        writer.Write("JSON_TABLE(");
        writer.Visit(value, 0);
        writer.Write(",'$' COLUMNS(v JSON PATH '$')) AS " + table + ")");
    }

}
