using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

// Collect integer order keys at the owning group. MySQL permits their correlated aggregate
// in a CTE. MariaDB instead permits it in JSON_TABLE and needs the byte-checked array writer.
internal sealed class MySqlOrderedAggregateWriter(AggregateCallNode call, ISqlWriter w)
{
    private bool Maria => w.Profile.Family == DatabaseFamily.MariaDb;
    private bool ArgBy => call.Operation is AggregateId.MinBy or AggregateId.MaxBy;
    private bool Percentile => SqlSemanticBuilder.Percentile(call.Operation);
    private bool Discrete => call.Operation is AggregateId.PercentileDisc or AggregateId.ApproxPercentileDisc;

    internal static bool Matches(AggregateId op, SqlProfile profile) =>
        profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb && SqliteOrderedAggregateWriter.Handles(op);

    internal static bool NativePartitionWindow(OverNode window, SqlProfile profile) =>
        profile.Family == DatabaseFamily.MariaDb && window.Function is AggregateCallNode a &&
        (a.Operation == AggregateId.Median || SqlSemanticBuilder.Percentile(a.Operation)) &&
        (window.InlineWindow ?? window.DeclaredWindow?.Definition) is
            { Frame: null, Order.IsEmpty: true, BaseWindowName: null };

    internal static void WriteWindow(OverNode window, AggregateCallNode call, ISqlWriter w)
    {
        var emitter = new MySqlOrderedAggregateWriter(call, w);
        if (!NativePartitionWindow(window, w.Profile)) throw emitter.Guard("ordered-set.window-frame");
        if (emitter.Percentile && (call.WithinGroup.Length != 1 || call.Arguments[0] is not (LiteralNode or ParameterNode)))
            throw emitter.Guard("ordered-set.direct-argument");
        var coordinate = emitter.Percentile ? call.WithinGroup[0].Expression : call.Arguments[0];
        var id = SqlSemanticBuilder.RelationalFieldType(coordinate)?.Id.Value;
        if (!SqliteStatisticsWriter.ExactInteger(coordinate) && id != "uint64" &&
            (emitter.Discrete || id is not ("float32" or "float64" or "decimal")))
            throw emitter.Guard("ordered-set.lossless-integer-cell");
        w.Write(emitter.Discrete ? "CAST(PERCENTILE_DISC(CAST(" : "CAST(PERCENTILE_CONT(CAST(");
        emitter.Fraction();
        w.Write(" AS DOUBLE)) WITHIN GROUP (ORDER BY ");
        emitter.Filtered(() => w.Visit(coordinate, 0));
        w.Write(emitter.SortDirectionSql() + ")");
        AggregateSqlWriter.Over(window.WindowName,window.InlineWindow,w);
        w.Write(emitter.Discrete ? " AS DECIMAL(20,0))" : " AS DOUBLE)");
    }

    internal static bool TryWrite(AggregateCallNode call, ISqlWriter w)
    {
        if (!Matches(call.Operation, w.Profile)) return false;
        bool boundFraction = SqlSemanticBuilder.Percentile(call.Operation) && call.Arguments[0] is ParameterNode;
        if (boundFraction)
        {
            w.Write("(CASE WHEN "); w.Visit(call.Arguments[0], 0);
            w.Write(" NOT BETWEEN 0 AND 1 THEN (SELECT 1 FROM (SELECT 1 UNION ALL SELECT 2) AS k_invalid_percentile) ELSE ");
        }
        string result = call.ResultType.Id.Value switch
        {
            "float64" => "DOUBLE",
            "decimal" => "DECIMAL(20,0)",
            "uint8" or "uint16" or "uint32" or "uint64" => "UNSIGNED",
            _ => "SIGNED"
        };
        w.Write("CAST(");
        new MySqlOrderedAggregateWriter(call, w).Write();
        w.Write(" AS " + result + ")");
        if (boundFraction) w.Write(" END)");
        return true;
    }

    private void Write()
    {
        if (Percentile && call.WithinGroup.IsEmpty) throw SqlSemanticBuilder.InvalidAggregate("Percentile needs one ordering key.");
        if (!ArgBy && call.WithinGroup.Length > 1) throw Guard("ordered-set.multiple-mode-keys");
        if (Percentile && call.Arguments[0] is not (ParameterNode or LiteralNode)) throw Guard("ordered-set.direct-argument");
        var scalar = call.WithinGroup.IsEmpty ? call.Arguments[0] : call.WithinGroup[0].Expression;
        ImmutableArray<SqlNode> cells = ArgBy ? [.. call.Arguments, .. call.WithinGroup.Select(s => s.Expression)] : [scalar];
        foreach (var cell in cells)
        {
            if (!SqliteStatisticsWriter.ExactInteger(cell) && SqlSemanticBuilder.RelationalFieldType(cell)?.Id.Value != "uint64")
                throw Guard("ordered-set.lossless-integer-cell");
            if (cell is not (ColumnNode or LiteralNode or ParameterNode)) throw Guard("ordered-set.cell-scope");
        }
        if (Maria && call.Filter is not null)
            SqlSemanticBuilder.RequireDuplicable(call.Filter,"ordered-set.repeated-filter",w.Profile);
        if (!cells.Any(c => c is ColumnNode))
        {
            // A constant-only aggregate in a nested SELECT would bind to the inner query.
            // Keep MIN over the actual outer group. This preserves empty-group and FILTER semantics.
            if (Percentile) { w.Write("(CASE WHEN "); Fraction(); w.Write(" IS NULL THEN NULL ELSE "); }
            w.Write("MIN("); Filtered(() => w.Visit(cells[0],0)); w.Write(")");
            if (Percentile) w.Write(" END)");
            return;
        }

        w.Write("(");
        if (!Maria)
        {
            w.Write("WITH k_order_bag(j) AS (SELECT JSON_ARRAYAGG("); Row(cells); w.Write(")), " +
                "k_order_rows AS (SELECT e.* FROM k_order_bag d CROSS JOIN ");
            Table(cells,() => w.Write("d.j")); w.Write(" WHERE e.k_present=1)");
        }
        if (ArgBy || call.Operation == AggregateId.Mode)
        {
            w.Write(" SELECT e.k0 FROM "); Rows(cells);
            if (ArgBy)
            {
                w.Write(" ORDER BY e.k1"); w.Write(call.Operation == AggregateId.MinBy ? " ASC" : " DESC");
                for (int i=0; i<call.WithinGroup.Length; i++)
                {
                    var sort=call.WithinGroup[i];
                    string key="e.k" + (i+2).ToString(CultureInfo.InvariantCulture);
                    if (sort.Nulls != NullOrder.Unspecified)
                        w.Write(", (" + key + " IS NULL)" + (sort.Nulls == NullOrder.First ? " DESC" : " ASC"));
                    w.Write(", " + key + Direction(sort.Direction));
                }
            }
            else
            {
                w.Write(Maria ? " AND e.k0 IS NOT NULL" : " WHERE e.k0 IS NOT NULL");
                w.Write(" GROUP BY e.k0 ORDER BY COUNT(*) DESC, e.k0" + SortDirectionSql());
            }
            w.Write(" LIMIT 1)");
            return;
        }
        if (Maria)
        {
            w.Write(Discrete ? "SELECT PERCENTILE_DISC(CAST(" : "SELECT PERCENTILE_CONT(CAST(");
            Fraction(); w.Write(" AS DOUBLE)) WITHIN GROUP (ORDER BY e.k0" + SortDirectionSql() + ") OVER () FROM ");
            Rows(cells); w.Write(" AND e.k0 IS NOT NULL LIMIT 1)");
            return;
        }

        w.Write(", k_order_n AS (SELECT e.k0 AS v, ROW_NUMBER() OVER (ORDER BY e.k0" + SortDirectionSql() +
            ") - 1 AS idx, COUNT(*) OVER () AS n FROM k_order_rows e WHERE e.k0 IS NOT NULL), " +
            "k_order_fraction(p) AS (SELECT "); Fraction();
        w.Write("), k_ranked AS (SELECT v, idx, ");
        w.Write(Discrete ? "GREATEST(0, CEIL(p*n)-1)" : "p*(n-1)");
        w.Write(" AS r FROM k_order_n CROSS JOIN k_order_fraction)");
        if (Discrete)
            w.Write(" SELECT MAX(CASE WHEN idx=r THEN v END) FROM k_ranked");
        else
            w.Write(", k_neighbors AS (SELECT MAX(CASE WHEN idx=FLOOR(r) THEN v END) AS lo," +
                " MAX(CASE WHEN idx=CEIL(r) THEN v END) AS hi, MAX(r-FLOOR(r)) AS f FROM k_ranked)" +
                " SELECT lo+f*(hi-lo) FROM k_neighbors");
        w.Write(")");
    }

    private void Rows(ImmutableArray<SqlNode> cells)
    {
        if (!Maria) { w.Write("k_order_rows e"); return; }
        Table(cells, () => MariaJsonAggregateWriter.WriteArray(() => Row(cells), () => { }, w));
        w.Write(" WHERE e.k_present=1");
    }

    private void Table(ImmutableArray<SqlNode> cells, Action argument)
    {
        w.Write("JSON_TABLE("); argument(); w.Write(", '$[*]' COLUMNS(k_present INT PATH '$[0]'");
        for (int i=0; i<cells.Length; i++)
            w.Write(", k" + i.ToString(CultureInfo.InvariantCulture) + " DECIMAL(20,0) PATH '$[" +
                (i+1).ToString(CultureInfo.InvariantCulture) + "]' ERROR ON ERROR");
        w.Write(")) AS e");
    }

    private void Row(ImmutableArray<SqlNode> cells) => Filtered(() =>
    {
        w.Write("JSON_ARRAY(1");
        foreach (var cell in cells) { w.Write(", "); w.Visit(cell,0); }
        w.Write(")");
    });

    private void Filtered(Action value)
    {
        if (call.Filter is null) { value(); return; }
        w.Write("CASE WHEN "); w.Visit(call.Filter,0); w.Write(" THEN "); value(); w.Write(" END");
    }

    private void Fraction()
    {
        if (!Percentile) { w.Write("0.5"); return; }
        w.Visit(call.Arguments[0], 0);
    }

    private string SortDirectionSql() => call.WithinGroup.IsEmpty ? " ASC" : Direction(call.WithinGroup[0].Direction);
    private static string Direction(SortDirection direction) => direction == SortDirection.Descending ? " DESC" : " ASC";
    private KordaOrmException Guard(string reason) => new("KORM-DIALECT-001",reason,
        "The ordered group requires a lossless, closed coordinate and a direct percentile argument.") { Profile = w.Profile };
}
