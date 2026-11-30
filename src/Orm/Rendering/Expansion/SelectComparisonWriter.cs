namespace Korda.Orm;

// SelectImpl's corresponding convenience methods are stubs in jOOQ 3.21.10.
// Bind SELECT operands in a single physical row before expanding their predicate.
internal static class SelectComparisonWriter
{
    internal static bool TryWrite(SqlNode node, ISqlWriter w)
    {
        if (node is CompareNode { Left: ScalarSubqueryNode, Comparison: ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom } direct)
        {
            WriteNullSafe(() => w.Visit(direct.Left, 0), () => w.Visit(direct.Right, 0),
                direct.Comparison == ComparisonKind.IsDistinctFrom, w);
            return true;
        }
        if (node is QuantifiedComparisonNode { Left: ScalarSubqueryNode, Source: ComparisonSource.Query,
            Right: QueryNode right, Comparison: ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom } q)
        {
            RequireScope(q, w);
            var names = new ExpansionNames(q);
            string lhs = Alias(names, w, "korda_subject"), rhs = Alias(names, w, "korda_candidates");
            string value = Alias(names, w, "korda_value");
            var projection = SqlSemanticBuilder.QueryOutputs(right);
            if (projection is not [var item] || q.Degree != 1) throw new KordaOrmException("KORM-QUERY-002", "Select.Quantifier", "Expected one candidate column.");
            string candidate = w.Quote(new([item.Alias]));
            bool fenced = w.Profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite;
            bool all = q.Quantifier == Quantifier.All;
            bool distinct = q.Comparison == ComparisonKind.IsDistinctFrom;
            void Compare(bool invert) => WriteNullSafe(() => w.Write(lhs + "." + value),
                () => w.Write(rhs + "." + candidate), distinct != invert, w);
            if (fenced)
            {
                w.Write("(WITH " + lhs + " AS MATERIALIZED (SELECT "); w.Visit(q.Left, 0);
                w.Write(" AS " + value + "), " + rhs + " AS MATERIALIZED ("); w.Visit(right, 0);
                w.Write(all ? ") SELECT NOT EXISTS (SELECT 1 FROM " : ") SELECT EXISTS (SELECT 1 FROM ");
                w.Write(rhs + " WHERE "); Compare(all); w.Write(") FROM " + lhs + ")");
            }
            else
            {
                // Inline derived tables keep enclosing CTE names visible in MariaDB.
                // MAX/MIN reduce only two-valued comparisons; their empty identities
                // give ANY=false and ALL=true. The parameter visits remain left first.
                w.Write(all ? "(SELECT COALESCE(MIN(" : "(SELECT COALESCE(MAX(");
                Compare(false); w.Write(all ? "), 1) FROM (SELECT " : "), 0) FROM (SELECT ");
                w.Visit(q.Left, 0); w.Write(" AS " + value + " LIMIT 1) AS " + lhs);
                w.Write(" CROSS JOIN (SELECT * FROM ("); w.Visit(right, 0);
                w.Write(") AS " + Alias(names, w, "korda_input") + " LIMIT 18446744073709551615) AS " + rhs + ")");
            }
            return true;
        }

        if (node is BetweenNode { Value: ScalarSubqueryNode } range)
            WriteRange(node, range.Value, range.Lower, range.Upper, false, range.Negated, w);
        else if (node is PredicateNode { Operation: PredicateOperation.BetweenSymmetric,
                     Arguments: [ScalarSubqueryNode subject, var lower, var upper] })
            WriteRange(node, subject, lower, upper, true, false, w);
        else return false;
        return true;
    }

    private static void WriteRange(SqlNode root, SqlNode subject, SqlNode lower, SqlNode upper, bool symmetric, bool negated, ISqlWriter w)
    {
        RequireScope(root, w);
        var names = new ExpansionNames(root);
        string row = Alias(names, w, "korda_bounds");
        string a = Alias(names, w, "subject"), b = Alias(names, w, "lo"), c = Alias(names, w, "hi");
        bool fenced = w.Profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite;
        if (fenced)
        {
            w.Write("(WITH " + row + " AS MATERIALIZED (SELECT "); Operands(); w.Write(") SELECT ");
            Predicate(); w.Write(" FROM " + row + ")");
        }
        else
        {
            w.Write("(SELECT "); Predicate(); w.Write(" FROM (SELECT "); Operands();
            w.Write(" LIMIT 1) AS " + row + ")");
        }

        void Operands()
        {
            w.Visit(subject, 0); w.Write(" AS " + a + ", "); w.Visit(lower, 0); w.Write(" AS " + b + ", ");
            w.Visit(upper, 0); w.Write(" AS " + c);
        }
        void Predicate()
        {
            if (negated) w.Write("NOT ");
            w.Write("(" + a + " BETWEEN " + b + " AND " + c);
            if (symmetric) w.Write(" OR " + a + " BETWEEN " + c + " AND " + b);
            w.Write(")");
        }
    }

    private static void RequireScope(SqlNode node, ISqlWriter w)
    {
        if (w.Profile.Family == DatabaseFamily.MariaDb && QuantifiedComparisons.OuterReferences(node).Count != 0)
            throw ExpansionSelect.Unsupported(w.Profile, "select.predicate.correlated-materialization");
    }

    private static string Alias(ExpansionNames names, ISqlWriter w, string stem) => w.Quote(new([names.Take(stem)]));

    private static void WriteNullSafe(Action left, Action right, bool distinct, ISqlWriter w)
    {
        bool mysql = w.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
        w.Write(mysql && distinct ? "(NOT (" : "("); left();
        w.Write(mysql ? " <=> " : distinct ? " IS DISTINCT FROM " : " IS NOT DISTINCT FROM ");
        right(); w.Write(mysql && distinct ? "))" : ")");
    }
}
