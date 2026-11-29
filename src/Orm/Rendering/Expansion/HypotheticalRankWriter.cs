namespace Korda.Orm;

// Rank is the ordinal of the inserted hypothetical row. Equal keys share the
// rank; the cumulative distribution includes all peers and the new row itself.
internal static class HypotheticalRankWriter
{
    internal static bool TryWrite(AggregateCallNode call, ISqlWriter w)
    {
        if (w.Profile.Family == DatabaseFamily.PostgreSql || !SqlSemanticBuilder.Hypothetical(call.Operation)) return false;
        if (call.WithinGroup.Length != 1 || call.Arguments.Length != 1)
            throw new KordaOrmException("KORM-DIALECT-001", "rank.multi-key",
                "This hypothetical-rank rule requires one declared ordering key.") { Profile = w.Profile };
        var order = call.WithinGroup[0];
        var hypothetical = call.Arguments[0];
        if (hypothetical is not (ParameterNode or LiteralNode))
            throw new KordaOrmException("KORM-DIALECT-001", "rank.direct-argument",
                "The direct argument must have a group-constant value.") { Profile = w.Profile };
        SqlSemanticBuilder.RequireDuplicable(order.Expression, "rank.key-duplication", w.Profile);
        if (call.Filter is not null) SqlSemanticBuilder.RequireDuplicable(call.Filter, "rank.filter-duplication", w.Profile);
        var descending = order.Direction == SortDirection.Descending;
        bool nullsFirst = order.Nulls == NullOrder.First || (order.Nulls == NullOrder.Unspecified && !descending);

        void GroupFilter()
        {
            if (call.Filter is null) return;
            w.Write("("); w.Visit(call.Filter, 0); w.Write(") AND ");
        }
        void Precedes(bool peers)
        {
            w.Write("(CASE WHEN "); w.Visit(order.Expression, 0); w.Write(" IS NULL THEN ");
            if (nullsFirst && peers) w.Write("TRUE");
            else if (!nullsFirst && !peers) w.Write("FALSE");
            else { w.Visit(hypothetical, 0); w.Write(peers ? " IS NULL" : " IS NOT NULL"); }
            w.Write(" WHEN "); w.Visit(hypothetical, 0); w.Write(nullsFirst ? " IS NULL THEN FALSE ELSE " : " IS NULL THEN TRUE ELSE ");
            w.Visit(order.Expression, 0); w.Write(descending ? (peers ? " >= " : " > ") : (peers ? " <= " : " < "));
            w.Visit(hypothetical, 0); w.Write(" END)");
        }
        void Count(bool peers)
        {
            w.Write("count(CASE WHEN "); GroupFilter(); Precedes(peers); w.Write(" THEN 1 END)");
        }
        void Size()
        {
            if (call.Filter is null) { w.Write("count(*)"); return; }
            w.Write("count(CASE WHEN "); w.Visit(call.Filter, 0); w.Write(" THEN 1 END)");
        }

        if (call.Operation == AggregateId.Rank) { w.Write("(1 + "); Count(false); w.Write(")"); return true; }
        if (call.Operation == AggregateId.DenseRank)
        {
            w.Write("(1 + count(DISTINCT CASE WHEN "); GroupFilter(); Precedes(false); w.Write(" THEN ");
            w.Visit(order.Expression, 0); w.Write(" END)");
            if (nullsFirst)
            {
                w.Write(" + coalesce(max(CASE WHEN "); GroupFilter(); w.Visit(order.Expression, 0);
                w.Write(" IS NULL AND "); w.Visit(hypothetical, 0); w.Write(" IS NOT NULL THEN 1 ELSE 0 END), 0)");
            }
            w.Write(")");
            return true;
        }
        w.Write("(CAST(");
        bool cumulative = call.Operation == AggregateId.CumeDist;
        if (cumulative) w.Write("1 + ");
        Count(cumulative);
        w.Write(w.Profile.Family == DatabaseFamily.Sqlite ? " AS REAL) / " : " AS DOUBLE) / ");
        if (cumulative) { w.Write("(1 + "); Size(); w.Write("))"); }
        else
        {
            // An empty group has percent-rank zero.
            w.Write("CASE WHEN "); Size(); w.Write(" = 0 THEN 1 ELSE "); Size(); w.Write(" END)");
        }
        return true;
    }
}
