namespace Korda.Orm;

// jOOQ RegrAvgX, RegrAvgY, RegrCount, RegrSxx and RegrSyy, 3c58109.
// Pair membership is tested without adding the coordinates (which could overflow).
internal static class RegressionSqlWriter
{
    internal static bool IsPair(AggregateId id) => id is AggregateId.Corr or AggregateId.CovarPop or
        AggregateId.CovarSamp or AggregateId.RegrCount or AggregateId.RegrAvgX or AggregateId.RegrAvgY or
        AggregateId.RegrSlope or AggregateId.RegrIntercept or AggregateId.RegrR2 or AggregateId.RegrSXX or
        AggregateId.RegrSXY or AggregateId.RegrSYY;

    internal static bool TryWrite(AggregateCallNode call, ISqlWriter writer, OverNode? window = null)
    {
        if (writer.Profile.Family == DatabaseFamily.PostgreSql || !IsPair(call.Operation)) return false;
        if (IntegralRegressionWriter.TryWrite(call, writer, window)) return true;
        var id = call.Operation;
        var squared = id is AggregateId.RegrSXX or AggregateId.RegrSYY;
        if (id is not (AggregateId.RegrCount or AggregateId.RegrAvgX or AggregateId.RegrAvgY) &&
            !(squared && writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)) return false;

        // A NULL in either coordinate excludes the entire pair. FILTER uses the same
        // pair membership rule as the group, before each individual aggregate/window.
        var x = call.Arguments[1];
        var y = call.Arguments[0];
        var coordinate = id is AggregateId.RegrAvgY or AggregateId.RegrSYY ? y : x;
        var partner = ReferenceEquals(coordinate, x) ? y : x;

        // Evaluating only a surviving coordinate is observable for a volatile function
        // or a failing expression. Preserve the native call's evaluation contract.
        SqlSemanticBuilder.RequireDuplicable(coordinate, "regression.pair-value", writer.Profile);

        void Aggregate(string name, bool toDouble)
        {
            writer.Write(name + "(CASE WHEN ");
            writer.Visit(partner, 0);
            writer.Write(" IS NOT NULL THEN ");
            if (toDouble) writer.Write("CAST(");
            writer.Visit(coordinate, 0);
            if (toDouble) writer.Write(writer.Profile.Family == DatabaseFamily.Sqlite ? " AS REAL)" : " AS DOUBLE)");
            writer.Write(" END)");
            AggregateSqlWriter.Filter(call, writer);
            if (window is not null) AggregateSqlWriter.Over(window.WindowName, window.InlineWindow, writer);
        }

        if (squared)
        {
            // Repeated evaluations of both coordinates, FILTER and window keys must be safe.
            SqlSemanticBuilder.RequireDuplicable(x, "regression.centered-square", writer.Profile);
            SqlSemanticBuilder.RequireDuplicable(y, "regression.centered-square", writer.Profile);
            if (call.Filter is not null) SqlSemanticBuilder.RequireDuplicable(call.Filter, "regression.centered-square", writer.Profile);
            AggregateSqlWriter.RequireRepeatableWindow(window, "regression.centered-square", writer.Profile);
            writer.Write("(");
            Aggregate("var_pop", true);
            writer.Write(" * ");
            Aggregate("count", false);
            writer.Write(")");
        }
        else Aggregate(id == AggregateId.RegrCount ? "count" : "avg", id != AggregateId.RegrCount);
        return true;
    }
}
