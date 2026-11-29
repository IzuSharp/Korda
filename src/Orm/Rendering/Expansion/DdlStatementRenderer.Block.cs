namespace Korda.Orm;

// A recursive writer can render a child into an isolated sink with its exact
// profile, lexical relation scope and lowering rules. It must reject any bind
// allocation. This operation cannot update the outer layout or output.
internal interface IStaticSqlBuffer
{
    string RenderWithoutParameters(SqlNode node);
}

internal sealed partial class DdlStatementRenderer
{
    private void Block(StatementBlockNode block)
    {
        Need(!Lite, "sqlite.anonymous-block");
        Need(family != DatabaseFamily.MySql, "mysql.anonymous-block.requires-stored-program");
        if (Pg) new BlockParameterGuard(this).Visit(block);
        BlockBody(block, true);
        if (Pg) WrapPostgreSqlBody();
    }

    private void WrapPostgreSqlBody()
    {
        // Include the complete rendered text: dialect literal grammars and quoted
        // identifiers can contain delimiter tokens absent from the source value.
        var sql = new System.Text.StringBuilder();
        foreach (var (text, child) in parts)
        {
            if (child is null) sql.Append(text);
            else if (writer is IStaticSqlBuffer buffer) sql.Append(buffer.RenderWithoutParameters(child));
            else if (child is LiteralNode { Value: TypedLiteral.TextValue value, Type.Id.Value: "text" })
            {
                Need(!value.Value.Contains('\0'), "postgresql.text.nul");
                sql.Append("E'").Append(value.Value.Replace("\\", "\\\\", StringComparison.Ordinal)
                    .Replace("'", "''", StringComparison.Ordinal)).Append("'");
            }
            else if (child is LiteralNode { Value: TypedLiteral.IntegerValue integer })
                sql.Append(integer.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            else
                Missing("postgresql.block.embedded-query-writer");
        }
        var body = sql.ToString();
        var delimiter = "$$";
        var suffix = 0;
        while (body.Contains(delimiter, StringComparison.Ordinal))
            delimiter = "$korda" + (++suffix).ToString(System.Globalization.CultureInfo.InvariantCulture) + "$";
        parts.Clear();
        Text("DO " + delimiter + " " + body + " " + delimiter);
    }

    private void BlockBody(StatementBlockNode block, bool outer)
    {
        Text(!Pg && outer ? "BEGIN NOT ATOMIC " : "BEGIN ");
        foreach (var statement in block.Statements)
        {
            switch (statement)
            {
                case StatementBlockNode nested:
                    BlockBody(nested, false);
                    break;
                case ControlStatementNode { Operation: ControlStatementKind.NullStatement }:
                    if (!Pg) continue;
                    Text("NULL");
                    break;
                case ControlStatementNode control:
                    if (Pg && control.Operation is ControlStatementKind.Savepoint or ControlStatementKind.RollbackToSavepoint
                            or ControlStatementKind.ReleaseSavepoint or ControlStatementKind.StartTransaction)
                        Need(false, "postgresql.block.transaction-command");
                    if (!Pg && control.Operation is ControlStatementKind.SetCatalog or ControlStatementKind.SetSchema)
                        Need(false, "mariadb.block.use");
                    Control(control);
                    break;
                case DdlCommandNode ddl:
                    SqlSemanticBuilder.CompleteDdl(ddl);
                    Command(ddl);
                    break;
                default:
                    parts.Add((null, statement));
                    break;
            }
            Text("; ");
        }
        Text("END");
    }

    private sealed class BlockParameterGuard(DdlStatementRenderer renderer) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            renderer.Need(node is not (ParameterNode or InNode), "postgresql.block.parameter");
            return Children(node);
        }
    }
}
