namespace Korda.Orm;

// jOOQ RowCondition, RowIsDistinctFrom, RowIsNull, RowIsNotNull and RowSubqueryCondition.
internal static class RowPredicatesWriter
{
    internal static bool TryWrite(SqlNode node, ISqlWriter writer)
    {
        switch (node)
        {
            case RowValueNode row:
                writer.Write("(");
                for (int i = 0; i < row.Items.Length; i++)
                {
                    if (i != 0) writer.Write(", ");
                    writer.Visit(row.Items[i], 0);
                }
                writer.Write(")");
                return true;
            case RowCompareNode comparison:
                Compare(comparison.Left, comparison.Comparison, comparison.Right);
                return true;
            case CompareNode { Left: RowValueNode left, Right: QueryNode right } subquery:
                Compare(left, subquery.Comparison, right);
                return true;
            case RowInNode membership:
                // MySQL 8.4 may simplify NOT IN over a table-free SELECT to positive IN
                // in the text protocol. XOR TRUE negates all three SQL truth values.
                bool negateResult = membership.Negated && membership.Query is SelectNode { From: null } &&
                    writer.Profile.Family == DatabaseFamily.MySql;
                writer.Write("(");
                writer.Visit(membership.Row, 0);
                writer.Write(membership.Negated && !negateResult ? " NOT IN (" : " IN (");
                writer.Visit(membership.Query, 0);
                writer.Write(negateResult ? ") XOR TRUE)" : "))");
                return true;
            case RowNullTestNode nulls:
                writer.Write("(");
                for (int i = 0; i < nulls.Row.Items.Length; i++)
                {
                    if (i != 0) writer.Write(" AND ");
                    writer.Write("("); writer.Visit(nulls.Row.Items[i], 0);
                    writer.Write(nulls.Negated ? ") IS NOT NULL" : ") IS NULL");
                }
                writer.Write(")");
                return true;
            default: return false;
        }

        void Compare(RowValueNode left, ComparisonKind op, SqlNode right)
        {
            bool mysql = writer.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            bool distinct = op is ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom;
            if (distinct && right is QueryNode query && writer.Profile.Family == DatabaseFamily.PostgreSql)
            {
                writer.Write(op == ComparisonKind.IsDistinctFrom ? "(NOT EXISTS (SELECT " : "(EXISTS (SELECT ");
                for (int i = 0; i < left.Items.Length; i++)
                {
                    if (i != 0) writer.Write(", ");
                    writer.Visit(left.Items[i], 0);
                }
                writer.Write(" INTERSECT ("); writer.Visit(query, 0); writer.Write(")))");
                return;
            }
            writer.Write(mysql && op == ComparisonKind.IsDistinctFrom ? "(NOT (" : "(");
            writer.Visit(left, 0);
            writer.Write(op switch {
                ComparisonKind.Eq => " = ", ComparisonKind.Ne => " <> ", ComparisonKind.Lt => " < ",
                ComparisonKind.Le => " <= ", ComparisonKind.Gt => " > ", ComparisonKind.Ge => " >= ",
                _ when mysql && distinct => " <=> ",
                ComparisonKind.IsDistinctFrom => " IS DISTINCT FROM ", ComparisonKind.IsNotDistinctFrom => " IS NOT DISTINCT FROM ",
                _ => throw new KordaOrmException("KORM-QUERY-002", "RowComparison", "Invalid row comparison operator.") });
            if (right is QueryNode) writer.Write("(");
            writer.Visit(right, 0);
            if (right is QueryNode) writer.Write(")");
            writer.Write(mysql && op == ComparisonKind.IsDistinctFrom ? "))" : ")");
        }
    }
}
