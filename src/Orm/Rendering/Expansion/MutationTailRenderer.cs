using System.Collections.Immutable;

namespace Korda.Orm;

internal static class MutationTailRenderer
{
    internal static void KeyPredicate(DmlNode command, TableNode target, ImmutableArray<SqlNode> sources,
        SqlNode? where, ISqlWriter writer)
    {
        var keys = MutationTail.KeyColumns(target, writer.Profile);
        var mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        string qualifier = writer.Quote(new([target.Alias ?? target.Name.Segments[^1]])) + ".";
        if (keys.Length > 1) writer.Write("(");
        Columns(qualifier);
        if (keys.Length > 1) writer.Write(")");
        writer.Write(" IN (SELECT ");
        if (mysql)
        {
            // Materialize the bounded target keyset before reading the write target. MySQL and
            // MariaDB prohibit a LIMIT directly in an IN subquery.
            Columns("");
            writer.Write(" FROM (SELECT ");
        }
        Columns(qualifier);
        writer.Write(" FROM "); writer.Visit(target, 0);
        foreach (var source in sources) { writer.Write(" CROSS JOIN "); writer.Visit(source, 0); }
        if (where is not null) { writer.Write(" WHERE "); writer.Visit(where, 0); }
        var (order, limit) = MutationTail.Get(command);
        Tail(order, limit, writer);
        if (mysql) writer.Write(") AS " + writer.Quote(new(["__korda_target_keys"])));
        writer.Write(")");

        void Columns(string prefix)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) writer.Write(", ");
                writer.Write(prefix + writer.Quote(new([keys[i]])));
            }
        }
    }

    internal static void Tail(ImmutableArray<SortNode> order, SqlNode? limit, ISqlWriter writer)
    {
        bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        if (!order.IsEmpty) writer.Write(" ORDER BY ");
        for (int i = 0; i < order.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            var sort = order[i];
            if (mysql && MutationTail.ReorderNulls(sort))
            {
                writer.Write("("); writer.Visit(sort.Expression, 0); writer.Write(" IS NULL)");
                writer.Write(sort.Nulls == NullOrder.First ? " DESC, " : " ASC, ");
            }
            writer.Visit(sort.Expression, 0);
            writer.Write(sort.Direction == SortDirection.Descending ? " DESC" : " ASC");
            if (!mysql && sort.Nulls != NullOrder.Unspecified)
                writer.Write(sort.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
        }
        if (limit is null) return;
        writer.Write(" LIMIT ");
        if (limit is ParameterNode parameter)
        {
            var constraint = parameter.Type.Id.Value == "int32" ? ParameterValueConstraint.NonNegativeInt32 :
                ParameterValueConstraint.NonNegativeInt64;
            writer.Write(writer.NextParameter(parameter.Slot, -1, parameter.Type, constraint));
        }
        else writer.Visit(limit, 0);
    }
}
