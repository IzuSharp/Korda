namespace Korda.Orm;

internal static class SqliteOrderedAggregateWriter
{
    internal static bool Handles(AggregateId operation) => SqlSemanticBuilder.Percentile(operation) ||
        operation is AggregateId.MinBy or AggregateId.MaxBy or AggregateId.Median or AggregateId.Mode;

    internal static bool TryWrite(AggregateCallNode call, ISqlWriter w)
    {
        if (w.Profile.Family != DatabaseFamily.Sqlite || !Handles(call.Operation)) return false;
        if (call.Operation is AggregateId.MinBy or AggregateId.MaxBy)
        {
            var value = call.Arguments[0];
            var type = SqlSemanticBuilder.RelationalFieldType(value)?.Id.Value;
            if (!SqliteStatisticsWriter.ExactInteger(value) && type is not ("text" or "boolean"))
                throw Unsupported(w, "arg-by.sqlite-value");
            w.Write("json_extract(json_group_array("); w.Visit(value, 0); w.Write(" ORDER BY ");
            w.Visit(call.Arguments[1], 0); w.Write(call.Operation == AggregateId.MinBy ? " ASC" : " DESC");
            if (!call.WithinGroup.IsEmpty) { w.Write(", "); AggregateSqlWriter.WriteOrder(call.WithinGroup, w); }
            w.Write(")"); AggregateSqlWriter.Filter(call, w); w.Write(", '$[0]')");
            return true;
        }

        bool percentile = SqlSemanticBuilder.Percentile(call.Operation);
        if (percentile && call.WithinGroup.IsEmpty)
            throw SqlSemanticBuilder.InvalidAggregate("Percentile requires a declared ordering key.");
        var coordinate = call.WithinGroup.IsEmpty ? call.Arguments[0] : call.WithinGroup[0].Expression;
        if (!SqliteStatisticsWriter.ExactInteger(coordinate))
            throw Unsupported(w, "ordered-set.sqlite-coordinate-transport");
        if (coordinate is not (ParameterNode or LiteralNode or ColumnNode))
            throw Unsupported(w, "ordered-set.sqlite-coordinate-scope");
        if (percentile && call.Arguments[0] is not (ParameterNode or LiteralNode))
            throw Unsupported(w, "ordered-set.direct-argument");
        // Integer order statistics need the storage class expected by the declared decimal or double reader.
        if (percentile) w.Write("CAST(");
        WriteOrdered(call, w, coordinate, percentile);
        if (percentile) w.Write(call.Operation is AggregateId.PercentileDisc or AggregateId.ApproxPercentileDisc
            ? " AS TEXT)" : " AS REAL)");
        return true;
    }

    private static void WriteOrdered(AggregateCallNode call, ISqlWriter w, SqlNode coordinate, bool percentile)
    {
        if (coordinate is not ColumnNode)
        {
            if (percentile) { w.Write("(CASE WHEN "); w.Visit(call.Arguments[0], 0); w.Write(" IS NULL THEN NULL ELSE "); }
            w.Write("min("); w.Visit(coordinate, 0); w.Write(")"); AggregateSqlWriter.Filter(call, w);
            if (percentile) w.Write(" END)");
            return;
        }

        bool desc = !call.WithinGroup.IsEmpty && call.WithinGroup[0].Direction == SortDirection.Descending;
        w.Write("(WITH __k_ordered(v) AS MATERIALIZED (SELECT json_group_array("); w.Visit(coordinate, 0);
        w.Write(" ORDER BY "); w.Visit(coordinate, 0); w.Write(desc ? " DESC)" : " ASC)");
        w.Write(" FILTER (WHERE "); w.Visit(coordinate, 0); w.Write(" IS NOT NULL");
        if (call.Filter is not null) { w.Write(" AND ("); w.Visit(call.Filter, 0); w.Write(")"); }
        w.Write("))");

        if (call.Operation == AggregateId.Mode)
        {
            w.Write(" SELECT e.value FROM __k_ordered, json_each(__k_ordered.v) e GROUP BY e.value " +
                "ORDER BY count(*) DESC, e.value " + (desc ? "DESC" : "ASC") + " LIMIT 1)");
            return;
        }

        w.Write(", __k_position(v,n,p) AS (SELECT v,json_array_length(v),");
        if (percentile) w.Visit(call.Arguments[0], 0); else w.Write("0.5");
        w.Write(" FROM __k_ordered)");
        if (call.Operation is AggregateId.PercentileDisc or AggregateId.ApproxPercentileDisc)
        {
            // First order statistic with cumulative proportion >= p, including p=0.
            w.Write(", __k_rank(v,r) AS (SELECT v,p*n FROM __k_position) SELECT json_extract(v,'$[' || " +
                "max(0,CAST(r AS INTEGER) + (r>CAST(r AS INTEGER))-1) || ']') FROM __k_rank)");
            return;
        }
        w.Write(", __k_rank(v,n,r) AS (SELECT v,n,p*max(0,n-1) FROM __k_position)," +
            " __k_neighbors(lo,hi,f) AS (SELECT json_extract(v,'$[' || CAST(r AS INTEGER) || ']'), " +
            "json_extract(v,'$[' || max(0,min(n-1,CAST(r AS INTEGER)+1)) || ']'), r-CAST(r AS INTEGER) FROM __k_rank)" +
            " SELECT lo+f*(hi-lo) FROM __k_neighbors)");
    }

    private static KordaOrmException Unsupported(ISqlWriter w, string reason) => new("KORM-DIALECT-001", reason,
        "The ordered group requires a lossless SQLite scalar representation and a known grouping scope.") { Profile = w.Profile };
}
