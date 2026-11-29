using System.Collections.Immutable;

namespace Korda.Orm;

internal static class MutationStatementRenderer
{
    // Root validation supplies the complete lexical CTE and relation scope before the statement is visited.
    internal static void Write(DmlNode command, ISqlWriter writer)
    {
        DmlValidator.ValidateProfile(command, writer.Profile);
        var (target, sources, where, allowAll) = command switch
        {
            UpdateNode update => (update.Target, update.From, update.Where, update.AllowAllRows),
            DeleteNode delete => (delete.Target, delete.Using, delete.Where, delete.AllowAllRows),
            _ => throw DmlValidator.Invalid("Mutation", "Expected UPDATE or DELETE.")
        };
        if (where is null && !allowAll)
            throw new KordaOrmException("KORM-QUERY-003", "Mutation", "Choose a WHERE predicate or call AllRows.");
        if (command is UpdateNode { Assignments.IsEmpty: true })
            throw DmlValidator.Invalid("Update", "UPDATE requires at least one assignment.");

        var ctes = DmlValidator.Ctes(command);
        if (!ctes.IsEmpty)
        {
            writer.Write(ctes.Any(cte => cte.UsesRecursiveKeyword) ? "WITH RECURSIVE " : "WITH ");
            Relations(ctes, ", ");
            writer.Write(" ");
        }
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        bool boundedKeys = MutationTail.KeySelection(command, writer.Profile);
        if (command is UpdateNode assign)
        {
            writer.Write("UPDATE "); writer.Visit(target, 0);
            if (mysql) CrossJoin(sources);
            writer.Write(" SET ");
            UpdateAssignmentRenderer.Write(assign, writer);
            if (!mysql && !sources.IsEmpty) { writer.Write(" FROM "); Relations(sources, ", "); }
        }
        else if (mysql && !sources.IsEmpty && !boundedKeys)
        {
            writer.Write("DELETE "); writer.Write(writer.Quote(new([target.Alias ?? target.Name.Segments[^1]])));
            writer.Write(" FROM "); writer.Visit(target, 0);
            CrossJoin(sources);
        }
        else
        {
            writer.Write("DELETE FROM "); writer.Visit(target, 0);
            if (!sources.IsEmpty && !boundedKeys) { writer.Write(" USING "); Relations(sources, ", "); }
        }
        if (boundedKeys)
        {
            writer.Write(" WHERE ");
            MutationTailRenderer.KeyPredicate(command, target, sources, where, writer);
            // The keyset chooses target rows. The outer UPDATE predicate also selects the
            // matching FROM row used by the assignment and preserves upstream occurrence order.
            if (command is UpdateNode && where is not null) { writer.Write(" AND ("); writer.Visit(where, 0); writer.Write(")"); }
        }
        else
        {
            if (where is not null) { writer.Write(" WHERE "); writer.Visit(where, 0); }
            var (order, limit) = MutationTail.Get(command);
            MutationTailRenderer.Tail(order, limit, writer);
        }
        if (DmlValidator.Returning(command) is { } returning)
        {
            writer.Write(" RETURNING ");
            writer.Visit(returning, 0);
        }

        void CrossJoin(ImmutableArray<SqlNode> nodes)
        {
            foreach (var node in nodes) { writer.Write(" CROSS JOIN "); writer.Visit(node, 0); }
        }
        void Relations<T>(ImmutableArray<T> nodes, string delimiter) where T : SqlNode
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                if (i > 0) writer.Write(delimiter);
                writer.Visit(nodes[i], 0);
            }
        }
    }
}
