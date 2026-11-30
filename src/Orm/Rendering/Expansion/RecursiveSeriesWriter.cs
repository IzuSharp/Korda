namespace Korda.Orm;

// Port of the recursive CTE in jOOQ 3.21.10 GenerateSeries, corrected for signed steps,
// NULL/zero, arithmetic endpoints and MariaDB's warning-only recursion limit.
internal static class RecursiveSeriesWriter
{
    internal static void Write(TableFunctionNode node, ISqlWriter writer)
    {
        bool sqlite = writer.Profile.Family == DatabaseFamily.Sqlite;
        if ((!sqlite && writer.Profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb)) ||
            node.Arguments.Any(a => !Standalone(a)))
            throw ExpansionSelect.Unsupported(writer.Profile, "relation.generate-series.recursive");

        // No admitted argument references a sibling relation or an internal CTE name.
        // LIMIT prevents merging the single input row into the server's recursive arm.
        writer.Write("(WITH RECURSIVE bounds(lo, hi, step) AS ");
        if (sqlite) writer.Write("MATERIALIZED ");
        writer.Write("(SELECT ");
        for (int i = 0; i < node.Arguments.Length; i++)
        {
            if (i > 0) writer.Write(", ");
            if (!sqlite) writer.Write("CAST(");
            writer.Visit(node.Arguments[i], 0);
            if (!sqlite) writer.Write(" AS SIGNED)");
        }
        if (node.Arguments.Length == 2) writer.Write(", 1");
        writer.Write(" LIMIT 1), stream(v, n, hi, step) AS (SELECT lo, ");
        writer.Write(sqlite ? "1" : "CAST(1 AS SIGNED)");
        writer.Write(", hi, step FROM bounds WHERE CASE WHEN lo IS NULL OR hi IS NULL OR step IS NULL THEN 0 ");
        string failure = sqlite ? "abs(-9223372036854775808)" : "(SELECT k FROM (SELECT 1 AS k UNION ALL SELECT 2) AS invalid_series)";
        writer.Write("WHEN step = 0 THEN " + failure + " WHEN (step > 0 AND lo > hi) OR (step < 0 AND lo < hi) THEN 0 ");
        if (!sqlite)
        {
            // The engine needs one iteration per emitted row (including termination).
            // A capped MariaDB query can otherwise return a truncated prefix with warning 1931.
            string limit = writer.Profile.Family == DatabaseFamily.MySql ? "@@cte_max_recursion_depth" : "@@max_recursive_iterations";
            writer.Write("WHEN 1 + ABS(hi - lo) DIV ABS(step) > " + limit + " THEN " + failure + " ");
        }
        writer.Write("ELSE 1 END UNION ALL SELECT v + step, n + 1, hi, step FROM stream ");
        writer.Write("WHERE (step > 0 AND v + step <= hi) OR (step < 0 AND v + step >= hi)) SELECT v AS ");
        writer.Write(writer.Quote(new([node.Columns[0].Alias])));
        if (node.WithOrdinality)
        {
            writer.Write(", n AS ");
            writer.Write(writer.Quote(new([node.Columns[^1].Alias])));
        }
        writer.Write(" FROM stream) AS ");
        writer.Write(writer.Quote(new([node.Alias])));
    }

    internal static bool Standalone(SqlNode node) => node switch
    {
        ParameterNode or LiteralNode => true,
        ArithmeticNode arithmetic => QueryExpressions.Children(arithmetic).All(Standalone),
        CastNode cast => Standalone(cast.Value),
        _ => false
    };
}
