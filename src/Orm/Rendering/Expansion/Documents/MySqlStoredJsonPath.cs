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

    internal static TableNode? Table(SqlNode document, ColumnNode path, ISqlWriter writer)
    {
        if (writer is not RenderContext context || path.Type != SqlTypes.Text.Descriptor || path.ConversionId is not null ||
            context.Scope.UnqualifiedTarget == path.Relation) return null;
        if (document is ColumnNode column)
        {
            if (column.Relation != path.Relation || column.ConversionId is not null) return null;
        }
        else if (document is not (LiteralNode or ParameterNode) || writer.Profile.Family == DatabaseFamily.MariaDb) return null;
        return context.Scope.ReadTable(path.Relation);
    }

    internal static void Write(JsonConstructionNode node, SqlNode document, ColumnNode path, ISqlWriter writer, int enclosingBytes)
    {
        bool mysql = writer.Profile.Family == DatabaseFamily.MySql;
        writer.Write("(CASE WHEN ");
        writer.Visit(path, 0);
        writer.Write(" IS NULL THEN NULL WHEN ");
        writer.Write(Valid(Column(path, writer), mysql));
        writer.Write(" THEN ");
        if (!mysql)
        {
            string input = Column(path, writer);
            writer.Write("CASE WHEN " + Column((ColumnNode)document, writer) + " IS NOT NULL AND 1+LENGTH(" + input +
                ")-LENGTH(REPLACE(REPLACE(" + input + ",'.',''),'[',''))>@@max_recursive_iterations THEN " +
                "(SELECT n FROM (SELECT 1 AS n UNION ALL SELECT 2) AS depth_limit WHERE " + input + " IS NOT NULL) ELSE ");
        }
        MySqlJsonPathDefaults.Write(node, document, "$", true, writer, enclosingBytes, boundPath: path);
        if (!mysql) writer.Write(" END");
        // This failure is local to the selected row. The regular expression prevents
        // a malformed path from becoming a successful ON EMPTY / ON ERROR result.
        writer.Write(" ELSE (SELECT KORDA_JSON_COLUMN_PATH FROM JSON_TABLE(JSON_ARRAY(CHAR_LENGTH(");
        writer.Visit(path, 0);
        writer.Write(")),'$' COLUMNS(KORDA_JSON_COLUMN_PATH INT PATH '$.missing' ERROR ON EMPTY)) AS invalid_path) END)");
    }

    internal static string Valid(string path, bool mysql) => mysql ? "REGEXP_LIKE(" + path + "," + Regex + ",'c')" :
        "CONVERT(" + path + " USING utf8mb4) COLLATE utf8mb4_bin REGEXP " + Regex;

    internal static string Column(ColumnNode column, ISqlWriter writer) =>
        writer.Identifier(((RenderContext)writer).Scope.Relation(column.Relation)) + "." + writer.Identifier(column.Name);
}
