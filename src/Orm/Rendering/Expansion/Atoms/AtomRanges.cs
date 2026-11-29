namespace Korda.Orm;

internal static partial class AtomSqlWriter
{
    private static bool WriteRange(SqlNode node, ISqlWriter w)
    {
        if (node is BetweenNode { Value: RowValueNode subject, Lower: RowValueNode lower, Upper: RowValueNode upper } range
            && w.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
            SqlSemanticBuilder.RequireDuplicable(subject, "between.row.repeat", w.Profile);
            w.Write(range.Negated ? "(NOT (" : "(");
            w.Visit(subject, 0); w.Write(" >= "); w.Visit(lower, 0); w.Write(" AND ");
            w.Visit(subject, 0); w.Write(" <= "); w.Visit(upper, 0);
            w.Write(range.Negated ? "))" : ")");
            return true;
        }
        if (node is QuantifiedComparisonNode { Source: ComparisonSource.Array } q)
        {
            if (w.Profile.Family != DatabaseFamily.PostgreSql)
            {
                if (q.Right is not FunctionNode { Function: FunctionId.Array } array)
                    throw Unsupported(w, "comparison.quantified-array.storage");
                if (array.Arguments is [QueryNode query])
                {
                    w.Visit(QuantifiedComparisons.Lower(q with { Source = ComparisonSource.Query, Right = query }, w.Profile), 0);
                    return true;
                }
                WriteFixedQuantifier(q.Left, array, q.Quantifier == Quantifier.Any,
                    element => new CompareNode(q.Comparison, q.Left, element), w);
                return true;
            }
            w.Write("("); w.Visit(q.Left, 0);
            w.Write(ScalarPredicateWriter.ComparisonToken(q.Comparison));
            w.Write(q.Quantifier == Quantifier.Any ? "ANY (" : "ALL ("); w.Visit(q.Right, 0); w.Write("))");
            return true;
        }
        if (node is not PredicateNode p) return false;
        var args = p.Arguments;
        if (p.Operation == PredicateOperation.InFields)
        {
            w.Write("("); w.Visit(args[0], 0); w.Write(" IN (");
            for (int i = 1; i < args.Length; i++)
            {
                if (i > 1) w.Write(", ");
                w.Visit(args[i], 0);
            }
            w.Write("))");
            return true;
        }
        if (p.Operation == PredicateOperation.BetweenSymmetric)
        {
            if (w.Profile.Family == DatabaseFamily.PostgreSql)
            {
                w.Write("("); w.Visit(args[0], 0); w.Write(" BETWEEN SYMMETRIC ");
                w.Visit(args[1], 0); w.Write(" AND "); w.Visit(args[2], 0); w.Write(")");
            }
            else
            {
                foreach (var operand in args) SqlSemanticBuilder.RequireDuplicable(operand, "between.symmetric.repeat", w.Profile);
                w.Write("("); w.Visit(new BetweenNode(args[0], args[1], args[2], false), 0);
                w.Write(" OR "); w.Visit(new BetweenNode(args[0], args[2], args[1], false), 0); w.Write(")");
            }
            return true;
        }
        if (p.Operation != PredicateOperation.Overlaps) return false;
        var left = (RowValueNode)args[0];
        var right = (RowValueNode)args[1];
        bool temporal = left.Types[0].Id.Value is "date" or "time" or "timestamp" or "timestamptz";
        if (temporal && w.Profile.Family == DatabaseFamily.PostgreSql)
        {
            w.Write("("); w.Visit(left, 0); w.Write(" OVERLAPS "); w.Visit(right, 0); w.Write(")");
        }
        else
        {
            if (left.Types[1].Id.Value == "interval") throw Unsupported(w, "row.overlaps.interval");
            w.Write("("); w.Visit(right.Items[0], 0); w.Write(" <= "); w.Visit(left.Items[1], 0);
            w.Write(" AND "); w.Visit(left.Items[0], 0); w.Write(" <= "); w.Visit(right.Items[1], 0); w.Write(")");
        }
        return true;
    }
    private static void WriteFixedQuantifier(SqlNode left, FunctionNode array, bool any,
        Func<SqlNode, SqlNode> compare, ISqlWriter writer)
    {
        if (array.Arguments.Length != 1)
        {
            SqlSemanticBuilder.RequireDuplicable(left, "comparison.quantified-array.repeat", writer.Profile);
            foreach (var element in array.Arguments)
                SqlSemanticBuilder.RequireDuplicable(element, "comparison.quantified-array.short-circuit", writer.Profile);
        }
        if (array.Arguments.IsEmpty) { writer.Write(any ? "(1 = 0)" : "(1 = 1)"); return; }
        writer.Write("(");
        for (int i = 0; i < array.Arguments.Length; ++i)
        {
            if (i != 0) writer.Write(any ? " OR " : " AND ");
            writer.Visit(compare(array.Arguments[i]), 0);
        }
        writer.Write(")");
    }

}
