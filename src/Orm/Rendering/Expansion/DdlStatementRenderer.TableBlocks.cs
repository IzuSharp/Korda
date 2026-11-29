using System.Collections.Immutable;

namespace Korda.Orm;

internal sealed partial class DdlStatementRenderer
{
    // CreateTableImpl.accept0 creates the table, applies its comment, then builds the
    // declared indexes in order. Keep those operations in one atomic PostgreSQL request.
    private void PostgreSqlTableWithObjects(DdlCommandNode ddl, DefineTable table)
    {
        var commands = ImmutableArray.CreateBuilder<SqlNode>();
        commands.Add(ddl with { Actions = [table with
        {
            Elements = [.. table.Elements.Where(e => e is not TableIndexElement)], Comment = null
        }] });
        if (table.Comment is { } comment)
            commands.Add(ddl with { Verb = DdlVerb.Comment, Object = DdlObject.CommentTarget, Existence = DdlExistence.Default,
                Actions = [new CommentOn(DdlTargetKind.Table, [], true, comment)] });
        foreach (var index in table.Elements.OfType<TableIndexElement>())
        {
            Need(index.Definition.Table == ddl.Name, "create.inline-index.owner");
            commands.Add(ddl with { Object = DdlObject.Index, Name = index.Name, Existence = DdlExistence.Default,
                Actions = [index.Definition] });
        }
        var child = new DdlStatementRenderer(writer);
        child.Block(new StatementBlockNode(commands.ToImmutable()));
        parts.AddRange(child.parts);
    }

    // ALTER COLUMN lacks an IF EXISTS predicate. Lock the target before inspecting
    // pg_attribute, and leave errors from renaming, conversion and constraints visible.
    private void PostgreSqlColumnChange(DdlCommandNode ddl, ChangeColumnDefinition change)
    {
        var target = ddl.Name!;
        var oldName = change.OldName.Slice(change.OldName.Segments.Length - 1, 1);
        var newName = change.Column.Name.Slice(change.Column.Name.Segments.Length - 1, 1);
        var child = new DdlStatementRenderer(writer);
        child.Text("BEGIN ");
        if (ddl.Existence == DdlExistence.IfExists)
            child.Text("BEGIN ");
        child.Words("LOCK TABLE ", target);
        child.Text(" IN ACCESS EXCLUSIVE MODE; ");
        if (ddl.Existence == DdlExistence.IfExists)
            child.Text("EXCEPTION WHEN undefined_table OR invalid_schema_name THEN RETURN; END; ");
        bool conditional = change.Existence == DdlExistence.IfExists;
        if (conditional)
        {
            child.Text("IF EXISTS (SELECT 1 FROM pg_catalog.pg_attribute WHERE attrelid = ");
            child.Literal(writer.Identifier(target));
            child.Text("::pg_catalog.regclass AND attnum > 0 AND NOT attisdropped AND attname = ");
            child.PostgresAttributeName(oldName);
            child.Text(") THEN ");
        }
        if (oldName != newName)
        {
            child.Text("IF ");
            child.PostgresAttributeName(oldName);
            child.Text(" <> ");
            child.PostgresAttributeName(newName);
            child.Text(" THEN ");
            child.Words("ALTER TABLE ", target);
            child.Words(" RENAME COLUMN ", oldName);
            child.Words(" TO ", newName);
            child.Text("; END IF; ");
        }
        child.Words("ALTER TABLE ", target);
        child.Text(" ");
        child.TableAlterAction(change with { OldName = newName, Column = change.Column with { Name = newName }, Existence = DdlExistence.Default });
        child.Text("; ");
        if (conditional) child.Text("END IF; ");
        child.Text("END");
        child.WrapPostgreSqlBody();
        parts.AddRange(child.parts);
    }
    private void PostgresAttributeName(SqlName name)
    {
        Text("(pg_catalog.parse_ident(");
        Literal(writer.Identifier(name));
        Text("))[1]::pg_catalog.name");
    }

}
