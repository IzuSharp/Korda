namespace Korda.Orm;

// Backend-only roles. The frame stays in the SELECT that owns its window.
// The scalar calculation reads exactly that row's collected coordinates.
internal abstract record SqliteStatisticPart(NodeKind Role) : SqlNode(Role);
internal sealed record SqliteStatisticFrame(OverNode Window, AggregateCallNode Call) : SqliteStatisticPart(NodeKind.AggregateCall);
internal sealed record SqliteStatisticResult(ColumnNode Coordinates, AggregateId Operation) : SqliteStatisticPart(NodeKind.Function);

internal static class SqliteWindowStatistics
{
    internal static bool Match(SqlNode node) => node is OverNode { Function: AggregateCallNode
        { Operation: AggregateId.VarPop or AggregateId.VarSamp or AggregateId.StddevPop or AggregateId.StddevSamp } };

    private sealed class Find : ExpansionTree
    {
        internal bool Found { get; private set; }
        protected override SqlNode RewriteNode(SqlNode node)
        {
            if (Match(node)) Found = true;
            return Found || node is QueryNode ? node : Children(node);
        }
    }

    internal static bool Contains(SqlNode node)
    {
        var detector = new Find();
        detector.Visit(node);
        return detector.Found;
    }

    internal static bool TryWrite(SqlNode node, ISqlWriter w, int precedence)
    {
        if (w.Profile.Family != DatabaseFamily.Sqlite) return false;
        switch (node)
        {
            case SelectNode s when s.Projection.Any(p => Contains(p.Expression)) ||
                s.OrderBy.Any(k => Contains(k.Expression)) || s.Distinct.Keys.Any(Contains):
                w.Visit(RankedSelections.Statistics(s, w.Profile), precedence);
                return true;
            case SqliteStatisticFrame frame:
                var call = frame.Call;
                var value = call.Arguments[0];
                if (!SqliteStatisticsWriter.ExactInteger(value))
                    throw ExpansionSelect.Unsupported(w.Profile, "statistics.sqlite-coordinate-transport");
                if (call.Distinct || !call.WithinGroup.IsEmpty || value is not (ColumnNode or LiteralNode or ParameterNode))
                    throw ExpansionSelect.Unsupported(w.Profile, "statistics.sqlite-coordinate-scope");
                w.Write("json_group_array(");
                w.Visit(value, 0);
                w.Write(")");
                AggregateSqlWriter.Filter(call, w);
                AggregateSqlWriter.Over(frame.Window.WindowName, frame.Window.InlineWindow, w);
                return true;
            case SqliteStatisticResult result:
                w.Write("(WITH RECURSIVE __k_stats_data(v) AS MATERIALIZED (SELECT ");
                w.Visit(result.Coordinates, 0);
                SqliteStatisticsWriter.Fold(result.Operation, false, w);
                return true;
            default:
                return false;
        }
    }
}
