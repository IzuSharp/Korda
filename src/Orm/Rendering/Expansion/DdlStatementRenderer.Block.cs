namespace Korda.Orm;

internal sealed partial class DdlStatementRenderer
{
    private void Block(StatementBlockNode block)
    {
        Need(!Lite, "sqlite.anonymous-block");
        Need(family != DatabaseFamily.MySql, "mysql.anonymous-block.requires-stored-program");
        BlockBody(block, true);
        if (!Pg) return;

        // A PostgreSQL DO body is a string constant. Choose its delimiter after all
        // nested identifier tokens and literal contents have been validated.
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
                    if (Pg) Missing("postgresql.block.embedded-query-writer");
                    parts.Add((null, statement));
                    break;
            }
            Text("; ");
        }
        Text("END");
        // Complex children need the common writer to render their complete text in
        // isolation before the delimiter can be chosen. Existing scalar literal
        // recipes other than text below contain no caller-controlled SQL tokens.
        if (Pg && parts.Any(p => p.Child is not (null or LiteralNode { Value: TypedLiteral.TextValue or
            TypedLiteral.IntegerValue or TypedLiteral.UnsignedValue or TypedLiteral.BooleanValue or TypedLiteral.NullValue })))
            Missing("postgresql.block.embedded-query-writer");
    }
}
