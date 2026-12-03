using System.Text;

namespace Korda.Orm;

internal static class MySqlStoredJsonPath
{
    // ICU and PCRE both treat \A and \z as absolute anchors. Encode the pattern
    // independently of the active connection's NO_BACKSLASH_ESCAPES setting.
    private const string Index = "(?:0|[1-9][0-9]{0,8}|1[0-9]{9}|20[0-9]{8}|21[0-3][0-9]{7}|" +
        "214[0-6][0-9]{6}|2147[0-3][0-9]{5}|21474[0-7][0-9]{4}|214748[0-2][0-9]{3}|" +
        "2147483[0-5][0-9]{2}|21474836[0-3][0-9]|214748364[0-7])";
    private const string Pattern = @"\A[ \t\n\r]*(?:(?:[sS][tT][rR][iI][cC][tT]|[lL][aA][xX])[ \t\n\r]*)?" +
        @"\$(?:\.[A-Za-z_][A-Za-z0-9_]*|\[" + Index + @"\])*[ \t\n\r]*\z";
    private static readonly string Regex = "CONVERT(0x" + Convert.ToHexString(Encoding.ASCII.GetBytes(Pattern)) + " USING utf8mb4)";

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
        if (path is ColumnNode column)
        {
            string selector = Column(column, writer);
            writer.Write("(CASE WHEN " + selector + " IS NULL THEN NULL WHEN NOT (" + Valid(selector, mysql) + ") THEN " +
                "(SELECT KORDA_JSON_COLUMN_PATH FROM JSON_TABLE(JSON_ARRAY(CHAR_LENGTH(" + selector +
                ")),'$' COLUMNS(KORDA_JSON_COLUMN_PATH INT PATH '$.missing' ERROR ON EMPTY)) AS invalid_path) ELSE ");
        }
        if (!mysql)
        {
            writer.Write("(CASE WHEN ");
            writer.Visit(document, 0);
            writer.Write(" IS NOT NULL AND 1+LENGTH(");
            WritePath(path, writer);
            writer.Write(")-LENGTH(REPLACE(REPLACE(");
            WritePath(path, writer);
            writer.Write(",'.',''),'[',''))>@@max_recursive_iterations THEN (SELECT n FROM " +
                "(SELECT 1 AS n UNION ALL SELECT 2) AS depth_limit WHERE ");
            WritePath(path, writer);
            writer.Write(" IS NOT NULL) ELSE ");
        }
        MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, boundPath: path);
        if (!mysql) writer.Write(" END)");
        if (path is ColumnNode) writer.Write(" END)");
    }

    internal static void WritePath(SqlNode path, ISqlWriter writer) =>
        writer.Visit(path is ParameterNode parameter ? parameter with { Constraint = ParameterValueConstraint.MySqlJsonMemberIndexPath } : path, 0);

    internal static string Valid(string path, bool mysql) => mysql ? "REGEXP_LIKE(" + path + "," + Regex + ",'c')" :
        "CONVERT(" + path + " USING utf8mb4) COLLATE utf8mb4_bin REGEXP " + Regex;

    internal static string Column(ColumnNode column, ISqlWriter writer) =>
        writer.Identifier(((RenderContext)writer).Scope.Relation(column.Relation)) + "." + writer.Identifier(column.Name);
}
