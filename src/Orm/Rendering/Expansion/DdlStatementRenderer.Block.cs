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
        // A PostgreSQL DO body is a string constant. Choose its delimiter after all
        // nested identifier tokens and literal contents have been validated.
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Child is not { } child || child is LiteralNode { Value: TypedLiteral.TextValue or
                    TypedLiteral.IntegerValue or TypedLiteral.UnsignedValue or TypedLiteral.BooleanValue or TypedLiteral.NullValue })
                continue;
            if (writer is IStaticSqlBuffer buffer)
                parts[i] = (buffer.RenderWithoutParameters(child), null);
            else
                Missing("postgresql.block.embedded-query-writer");
        }
        var delimiter = "$$";
        var suffix = 0;
        while (parts.Any(p => p.Text?.Contains(delimiter, StringComparison.Ordinal) == true ||
            p.Child is LiteralNode { Value: TypedLiteral.TextValue text } && text.Value.Contains(delimiter, StringComparison.Ordinal)))
            delimiter = "$korda" + (++suffix).ToString(System.Globalization.CultureInfo.InvariantCulture) + "$";
        parts.Insert(0, ("DO " + delimiter + " ", null));
        Text(" " + delimiter);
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
