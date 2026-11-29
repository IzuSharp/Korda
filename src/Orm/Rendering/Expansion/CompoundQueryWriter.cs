// Adapted from jOOQ 3.21.10 SelectQueryImpl.accept and CommonTableExpressionImpl.accept (Apache-2.0).
using System.Collections.Immutable;

namespace Korda.Orm;

internal static class CompoundQueryWriter
{
    internal static void Write(SetNode set, ISqlWriter writer)
    {
        bool sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        var token = set.Operation switch
        {
            SetOperationKind.Union => " UNION ",
            SetOperationKind.UnionAll => " UNION ALL ",
            SetOperationKind.Intersect => " INTERSECT ",
            SetOperationKind.IntersectAll when !sqlite => " INTERSECT ALL ",
            SetOperationKind.Except => " EXCEPT ",
            SetOperationKind.ExceptAll when !sqlite => " EXCEPT ALL ",
            _ => throw ExpansionSelect.Unsupported(writer.Profile, "set." + set.Operation)
        };
        WriteWith(set.Ctes, writer);
        WriteOperand(set.Left, writer);
        writer.Write(token);
        WriteOperand(set.Right, writer);
        WriteOrder(set.OrderBy, writer);
        if (set.Limit is not null)
        {
            writer.Write(" LIMIT ");
            writer.Visit(set.Limit, 0);
        }
        if (set.Offset is null) return;
        if (set.Limit is null && writer.Profile.Family != DatabaseFamily.PostgreSql)
            writer.Write(sqlite ? " LIMIT -1" : " LIMIT 18446744073709551615");
        writer.Write(" OFFSET ");
        writer.Visit(set.Offset, 0);
    }

    // Each nested operand is a complete query block. SQLite only accepts a SELECT
    // in this position, so a derived table preserves both grouping and local tails.
    private static void WriteOperand(QueryNode operand, ISqlWriter writer)
    {
        bool group = operand is SetNode || operand is SelectNode s &&
            (!s.Ctes.IsEmpty || !s.OrderBy.IsEmpty || s.Limit is not null || s.Offset is not null || s.LockClause is not null);
        bool derived = group && writer.Profile.Family == DatabaseFamily.Sqlite;
        if (group) writer.Write(derived ? "SELECT * FROM (" : "(");
        writer.Visit(operand, 0);
        if (group) writer.Write(")");
    }

    private static void WriteOrder(ImmutableArray<SortNode> keys, ISqlWriter writer)
    {
        if (keys.IsEmpty) return;
        writer.Write(" ORDER BY ");
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        for (int index = 0; index < keys.Length; index++)
        {
            if (index > 0) writer.Write(", ");
            var key = keys[index];
            if (key.Expression is not AliasNode alias)
                throw new KordaOrmException("KORM-QUERY-001", "Set.OrderBy", "Compound ordering requires a declared output column.");
            string name = writer.Quote(new SqlName([alias.Alias]));
            if (mysql && key.Nulls != NullOrder.Unspecified)
            {
                writer.Write("(" + name + " IS NULL)" + (key.Nulls == NullOrder.First ? " DESC, " : " ASC, "));
            }
            writer.Write(name);
            writer.Write(key.Direction == SortDirection.Descending ? " DESC" : " ASC");
            if (!mysql && key.Nulls != NullOrder.Unspecified)
                writer.Write(key.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
        }
    }

    internal static void WriteWith(ImmutableArray<CteDefinitionNode> definitions, ISqlWriter writer)
    {
        if (definitions.IsEmpty) return;
        writer.Write(definitions.Any(d => d.Recursive) ? "WITH RECURSIVE " : "WITH ");
        for (int i = 0; i < definitions.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            var cte = definitions[i];
            bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            if (cte.Materialization != CteMaterialization.Default && (mysql || cte.Body is DmlNode) ||
                cte.Body is DmlNode && writer.Profile.Family != DatabaseFamily.PostgreSql)
                throw ExpansionSelect.Unsupported(writer.Profile, "cte." + (cte.Body is DmlNode ? "mutation" : "materialization"));
            writer.Write(writer.Quote(new SqlName([cte.Name])));
            writer.Write("(");
            for (int column = 0; column < cte.Columns.Columns.Length; column++)
            {
                if (column > 0) writer.Write(", ");
                writer.Write(writer.Quote(new SqlName([cte.Columns.Columns[column].Alias])));
            }
            writer.Write(cte.Materialization switch
            {
                CteMaterialization.Default => ") AS (",
                CteMaterialization.Materialized => ") AS MATERIALIZED (",
                CteMaterialization.NotMaterialized => ") AS NOT MATERIALIZED (",
                _ => throw new KordaOrmException("KORM-MODEL-001", "CTE", "Invalid materialization directive.")
            });
            writer.Visit(cte.Body, 0);
            writer.Write(")");
        }
        writer.Write(" ");
    }
}
