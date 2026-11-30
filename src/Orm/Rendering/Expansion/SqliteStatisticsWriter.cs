namespace Korda.Orm;

// SQLite 3.45 has no built-in statistical aggregates and its standard build need not
// include sqrt(). Collect coordinates at the owning group, then center them in two passes.
internal static class SqliteStatisticsWriter
{
    internal static bool ExactInteger(SqlNode node) => SqlSemanticBuilder.RelationalFieldType(node)?.Id.Value is
        "int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64";

    internal static bool RequiresGroupedInput(AggregateCallNode call, SqlProfile profile) =>
        profile.Family == DatabaseFamily.Sqlite && call.Operation is
            AggregateId.Corr or AggregateId.CovarPop or AggregateId.CovarSamp or AggregateId.RegrIntercept or
            AggregateId.RegrR2 or AggregateId.RegrSXX or AggregateId.RegrSXY or AggregateId.RegrSYY or AggregateId.RegrSlope or
            AggregateId.VarPop or AggregateId.VarSamp or AggregateId.StddevPop or AggregateId.StddevSamp;

    internal static bool TryWrite(AggregateCallNode call, ISqlWriter writer)
    {
        if (!RequiresGroupedInput(call, writer.Profile)) return false;
        // Passing integers through SQLite JSON retains their SQL INTEGER precision.
        // The standard JSON text conversion of REAL may lose significant bits.
        if (call.Arguments.Any(a => !ExactInteger(a)))
            throw Guard(writer, "statistics.sqlite-coordinate-transport");

        bool paired = call.Arguments.Length == 2;
        if (call.Arguments.Any(a => a is not (ColumnNode or ParameterNode or LiteralNode)))
            throw Guard(writer, "statistics.sqlite-coordinate-scope");
        if (!call.Arguments.Any(a => a is ColumnNode))
        {
            // An aggregate nested in a scalar SELECT with only constant arguments would
            // belong to the inner query. Keep a real COUNT on the caller's own group.
            ConstantGroup(call, writer);
            return true;
        }

        writer.Write("(WITH RECURSIVE __k_stats_data(v) AS MATERIALIZED (SELECT json_group_array(");
        if (paired)
        {
            writer.Write("json_array(");
            writer.Visit(call.Arguments[1], 0);
            writer.Write(", ");
            writer.Visit(call.Arguments[0], 0);
            writer.Write(")");
        }
        else writer.Visit(call.Arguments[0], 0);
        writer.Write(")");
        AggregateSqlWriter.Filter(call, writer);
        Fold(call.Operation, paired, writer);
        return true;
    }

    internal static void Fold(AggregateId operation, bool paired, ISqlWriter writer)
    {
        writer.Write("), __k_stats_xy(x,y) AS MATERIALIZED (SELECT ");
        if (paired)
            writer.Write("json_extract(e.value,'$[0]'),json_extract(e.value,'$[1]') FROM __k_stats_data d, json_each(d.v) e " +
                "WHERE json_type(e.value,'$[0]') <> 'null' AND json_type(e.value,'$[1]') <> 'null'");
        else writer.Write("e.value,e.value FROM __k_stats_data d, json_each(d.v) e WHERE e.type <> 'null'");

        // Subtract an actual coordinate before AVG or floating-point multiplication.
        // For adjacent large Int64s the exact small difference survives conversion.
        writer.Write("), __k_stats_origin(ox,oy) AS (SELECT x,y FROM __k_stats_xy LIMIT 1), " +
            "__k_stats_delta(dx,dy) AS MATERIALIZED (SELECT x-ox,y-oy FROM __k_stats_xy,__k_stats_origin), " +
            "__k_stats_mean(mx,my) AS (SELECT avg(dx),avg(dy) FROM __k_stats_delta), " +
            "__k_stats_m(n,xx,xy,yy) AS (SELECT count(*),sum((dx-mx)*(dx-mx)),sum((dx-mx)*(dy-my)),sum((dy-my)*(dy-my)) " +
            "FROM __k_stats_delta,__k_stats_mean)");

        string? radicand = operation switch
        {
            AggregateId.Corr => "xx*yy",
            AggregateId.StddevPop => "xx/nullif(n,0)",
            AggregateId.StddevSamp => "xx/nullif(n-1,0)",
            _ => null
        };
        if (radicand is not null)
            writer.Write(", __k_stats_root(i,v,z) AS (SELECT 0,v,CASE WHEN v>0 AND v<1 THEN 1.0 ELSE v END FROM " +
                "(SELECT " + radicand + " AS v FROM __k_stats_m) UNION ALL SELECT i+1,v,0.5*(z+v/z) FROM __k_stats_root " +
                "WHERE i<220 AND z>0 AND 0.5*(z+v/z)<z)");
        const string root = "__k_stats_answer.z";
        string result = operation switch
        {
            AggregateId.Corr => "xy/nullif(" + root + ",0)",
            AggregateId.StddevPop or AggregateId.StddevSamp => root,
            AggregateId.VarPop => "xx/nullif(n,0)",
            AggregateId.VarSamp => "xx/nullif(n-1,0)",
            AggregateId.CovarPop => "xy/nullif(n,0)",
            AggregateId.CovarSamp => "xy/nullif(n-1,0)",
            AggregateId.RegrSXX => "xx",
            AggregateId.RegrSXY => "xy",
            AggregateId.RegrSYY => "yy",
            AggregateId.RegrR2 => "CASE WHEN xx=0 THEN NULL WHEN yy=0 THEN 1.0 ELSE (xy/xx)*(xy/yy) END",
            AggregateId.RegrSlope => "xy/nullif(xx,0)",
            AggregateId.RegrIntercept => "oy+my-(xy/nullif(xx,0))*(ox+mx)",
            _ => throw new ArgumentOutOfRangeException(nameof(operation))
        };
        writer.Write(" SELECT " + result + " FROM __k_stats_m");
        if (radicand is not null)
            writer.Write(" CROSS JOIN (SELECT z FROM __k_stats_root ORDER BY i DESC LIMIT 1) AS __k_stats_answer");
        if (operation == AggregateId.RegrIntercept)
            writer.Write(" LEFT JOIN __k_stats_origin ON TRUE CROSS JOIN __k_stats_mean");
        writer.Write(")");
    }

    private static void ConstantGroup(AggregateCallNode call, ISqlWriter writer)
    {
        var id = call.Operation;
        writer.Write("(CASE WHEN count(");
        if (call.Arguments.Length == 2)
        {
            writer.Write("CASE WHEN "); writer.Visit(call.Arguments[0], 0);
            writer.Write(" IS NOT NULL THEN "); writer.Visit(call.Arguments[1], 0); writer.Write(" END");
        }
        else writer.Visit(call.Arguments[0], 0);
        writer.Write(")"); AggregateSqlWriter.Filter(call, writer);
        bool sample = id is AggregateId.StddevSamp or AggregateId.VarSamp or AggregateId.CovarSamp;
        writer.Write(sample ? " > 1 THEN " : " > 0 THEN ");
        writer.Write(id is AggregateId.Corr or AggregateId.RegrSlope or AggregateId.RegrIntercept or AggregateId.RegrR2
            ? "NULL" : "0.0");
        writer.Write(" ELSE NULL END)");
    }

    private static KordaOrmException Guard(ISqlWriter w, string rule) => new("KORM-DIALECT-001", rule,
        "This statistical shape needs a lossless coordinate transport and its owning SQL group.") { Profile = w.Profile };
}
