namespace Korda.Orm;

internal static class MySqlStoredJsonPath
{
    internal static TableNode? Table(SqlNode document, SqlNode path, ISqlWriter writer)
    {
        if (writer is not RenderContext context || document is not (ColumnNode or ParameterNode or LiteralNode))
            return null;
        var column = document as ColumnNode;
        var selector = path as ColumnNode;
        if (path is ParameterNode parameter)
        {
            if (parameter.Type != SqlTypes.Text.Descriptor) return null;
        }
        else if (selector is null || selector.Type != SqlTypes.Text.Descriptor || selector.ConversionId is not null)
            return null;
        var owner = selector ?? column;
        if (owner is null || context.Scope.UnqualifiedTarget == owner.Relation ||
            column is not null && (column.Relation != owner.Relation || column.ConversionId is not null)) return null;
        return context.Scope.ReadTable(owner.Relation);
    }

    internal static void Write(JsonConstructionNode node, SqlNode document, SqlNode path, ISqlWriter writer, int enclosingBytes)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        if (path is ColumnNode column) WritePathGuard(column, writer);
        if (!mysql)
        {
            writer.Write("(CASE ");
            if (document is ColumnNode physical)
            {
                // The inner scan must never evaluate malformed text from another row.
                // Parse this selected document explicitly so its original error survives.
                string input = Column(physical, writer);
                writer.Write("WHEN JSON_VALID(" + input + ")=0 THEN (SELECT invalid_doc.n FROM JSON_TABLE(" + input +
                    ",'$' COLUMNS(n INT EXISTS PATH '$')) AS invalid_doc) ");
            }
            writer.Write("WHEN ");
            writer.Visit(document, 0);
            writer.Write(" IS NOT NULL AND ");
            MySqlMemberIndexTokens.WriteDepth(path, writer);
            writer.Write(">@@max_recursive_iterations THEN (SELECT n FROM " +
                "(SELECT 1 AS n UNION ALL SELECT 2) AS depth_limit WHERE ");
            WritePath(path, writer);
            writer.Write(" IS NOT NULL) ELSE ");
        }
        MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, boundPath: path);
        if (!mysql) writer.Write(" END)");
        if (path is ColumnNode) writer.Write(" END)");
    }

    internal static void WritePathGuard(ColumnNode column, ISqlWriter writer, Action? onNull = null)
    {
        string selector = Column(column, writer);
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write("(CASE WHEN " + selector + " IS NULL THEN ");
        if (onNull is null) writer.Write("NULL");
        else onNull();
        writer.Write(" WHEN NOT (" + MySqlMemberIndexTokens.Valid(selector, mysql) + ") THEN " +
            "(SELECT KORDA_JSON_COLUMN_PATH FROM JSON_TABLE(JSON_ARRAY(CHAR_LENGTH(" + selector +
            ")),'$' COLUMNS(KORDA_JSON_COLUMN_PATH INT PATH '$.missing' ERROR ON EMPTY)) AS invalid_path) ELSE ");
    }

    internal static void WritePath(SqlNode path, ISqlWriter writer) =>
        writer.Visit(path is ParameterNode parameter ? parameter with { Constraint = ParameterValueConstraint.MySqlJsonMemberIndexPath } : path, 0);

    internal static string Column(ColumnNode column, ISqlWriter writer) =>
        writer.Identifier(((RenderContext)writer).Scope.Relation(column.Relation)) + "." + writer.Identifier(column.Name);
}
