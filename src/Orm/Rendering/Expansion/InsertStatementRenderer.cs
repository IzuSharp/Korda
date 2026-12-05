using System.Collections.Immutable;

namespace Korda.Orm;

internal static class InsertStatementRenderer
{
    internal static void Write(InsertNode command, ISqlWriter writer)
    {
        command = (InsertNode)DmlValidator.ValidateProfile(command, writer.Profile);
        var profile = writer.Profile;
        bool mysql = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (command.Source is null) throw DmlValidator.Invalid("Insert", "INSERT requires a values or query source.");
        if (mysql && command.Target.Alias is not null)
            throw Unsupported("KORM-DIALECT-001", "InsertTargetAlias", profile);
        if (profile.Family == DatabaseFamily.Sqlite && command.Source is DefaultValuesSource && command.Conflict is not null)
            throw Unsupported("KORM-DIALECT-004", "DefaultValuesConflict", profile);

        string? alias = null;
        if (profile.Family == DatabaseFamily.MySql && command.Source is ValuesSource && command.Conflict is not null)
            alias = NewAlias(command);
        if (!command.Ctes.IsEmpty)
        {
            writer.Write(command.Ctes.Any(cte => cte.UsesRecursiveKeyword) ? "WITH RECURSIVE " : "WITH ");
            List(command.Ctes, cte => writer.Visit(cte, 0)); writer.Write(" ");
        }
        writer.Write("INSERT INTO "); writer.Visit(command.Target, 0);
        if (!command.Columns.IsEmpty)
        {
            writer.Write(" ("); List(command.Columns, column => writer.Write(writer.Identifier(column.Name))); writer.Write(")");
        }
        switch (command.Source)
        {
            case ValuesSource values:
                writer.Write(" VALUES ");
                List(values.Rows, row =>
                {
                    writer.Write("("); List(row, value => writer.Visit(value, 0)); writer.Write(")");
                });
                if (alias is not null) { writer.Write(" AS "); writer.Write(writer.Quote(new([alias]))); }
                break;
            case QuerySource query:
                writer.Write(" ");
                if (profile.Family == DatabaseFamily.Sqlite && command.Conflict is not null)
                {
                    if (query.Query is SelectNode select)
                        writer.Visit(select.Where is null ? select with { Where = SqlSemanticBuilder.Truth(true) } : select, 0);
                    else
                    {
                        writer.Write("SELECT * FROM ("); writer.Visit(query.Query, 0);
                        writer.Write(") AS " + writer.Quote(new(["__korda_upsert_input"])) + " WHERE 1");
                    }
                }
                else writer.Visit(query.Query, 0);
                break;
            case DefaultValuesSource:
                writer.Write(mysql ? " () VALUES ()" : " DEFAULT VALUES");
                break;
            default: throw DmlValidator.Invalid("Insert", "Unknown INSERT source.");
        }
        if (command.Conflict is { } conflict)
        {
            if (mysql) writer.Write(" ON DUPLICATE KEY UPDATE ");
            else
            {
                writer.Write(" ON CONFLICT");
                switch (conflict.Target.Kind)
                {
                    case ConflictTargetKind.Columns:
                        writer.Write(" ("); List(conflict.Target.Columns, column => writer.Write(writer.Identifier(column.Name))); writer.Write(")");
                        break;
                    case ConflictTargetKind.Constraint:
                        writer.Write(" ON CONSTRAINT " + writer.Identifier(conflict.Target.Constraint!)); break;
                }
                if (conflict.Target.Predicate is { } index) { writer.Write(" WHERE "); writer.Visit(index, 0); }
                writer.Write(conflict.Action == ConflictAction.DoNothing ? " DO NOTHING" : " DO UPDATE SET ");
            }
            if (conflict.Action == ConflictAction.DoUpdate)
            {
                var lower = alias is null ? null : new IncomingRow(command.Target.Relation, alias);
                List(conflict.Assignments, assignment =>
                {
                    writer.Write(writer.Identifier(assignment.Target.Name) + " = ");
                    writer.Visit(lower?.Visit(assignment.Value) ?? assignment.Value, 0);
                });
                if (conflict.UpdateWhere is { } predicate) { writer.Write(" WHERE "); writer.Visit(predicate, 0); }
            }
        }
        if (command.Returning is { } result) { writer.Write(" RETURNING "); writer.Visit(result, 0); }

        void List<T>(ImmutableArray<T> items, Action<T> emit)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                emit(items[i]);
            }
        }
    }

    internal static void WriteExcluded(ExcludedNode excluded, ISqlWriter writer)
    {
        string column = writer.Identifier(excluded.Column);
        writer.Write(writer.Profile.Family switch
        {
            DatabaseFamily.MariaDb => "VALUES(" + column + ")",
            DatabaseFamily.MySql when excluded.InputAlias is { } alias => writer.Quote(new([alias])) + "." + column,
            DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite => writer.Quote(new(["excluded"])) + "." + column,
            _ => throw Unsupported("KORM-DIALECT-004", "ExcludedInputAlias", writer.Profile)
        });
    }

    private static KordaOrmException Unsupported(string code, string form, SqlProfile profile) =>
        new(code, form, $"The {form} grammar is unavailable for {profile.Family}.") { Profile = profile };

    private static string NewAlias(InsertNode command)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        new RelationNames(names).Visit(command);
        for (int i = 0; ; i++)
        {
            string alias = "__korda_new_" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!names.Contains(alias)) return alias;
        }
    }

    private sealed class IncomingRow(RelationId target, string alias) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node) => node is ExcludedNode e && e.Target == target
            ? e with { InputAlias = alias } : base.RewriteNode(node);
    }

    private sealed class RelationNames(HashSet<string> names) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node)
        {
            string? name = node switch
            {
                TableNode table => table.Alias ?? table.Name.Segments[^1],
                DerivedTableNode table => table.Alias, CteReferenceNode table => table.Alias,
                CteDefinitionNode cte => cte.Name, TableFunctionNode table => table.Alias,
                RelationDecorationNode table => table.Alias, SqlFragmentTableNode table => table.Alias,
                JsonTableNode table => table.Alias, XmlTableNode table => table.Alias,
                _ => null
            };
            if (name is not null) names.Add(name);
            return base.RewriteNode(node);
        }
    }
}
