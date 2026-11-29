using System.Collections.Immutable;

namespace Korda.Orm;

// Specification-based nullable reduction. RowSubqueryCondition.emulationUsingExists
// in jOOQ 3.21.10 is insufficient for a projected comparison whose result can be NULL.
internal static class QuantifiedComparisons
{
    internal static SqlNode Lower(QuantifiedComparisonNode node, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.PostgreSql) return node;
        if (node.Source != ComparisonSource.Query || node.Right is not QueryNode rhs)
            throw ExpansionSelect.Unsupported(profile, "quantifier.array-source");
        var names = new ExpansionNames(node);
        var projection = Projection(rhs);
        if (node.Degree < 1 || projection.Length != node.Degree || node.ComparisonTypes.Length != node.Degree)
            throw new KordaOrmException("KORM-QUERY-002", "QuantifiedComparison", "The comparison and query degrees differ.");

        var right = ExpansionSelect.Derived(rhs, names.Take("__korda_rhs"));
        var operands = projection.Select(item => (SqlNode)ExpansionSelect.Column(right.Relation, item)).ToImmutableArray();
        var compare = Compare(operands);
        var aggregateSource = ExpansionSelect.From(right, []);
        if (profile.Family == DatabaseFamily.MariaDb)
        {
            if (OuterReferences(rhs).Count != 0)
            {
                if (rhs is not SelectNode { Distinct.Kind: SelectDistinctKind.All, GroupBy.IsEmpty: true,
                    Windows.IsEmpty: true, Ctes.IsEmpty: true, Having: null, Qualify: null,
                    LockClause: null, Seek: null, Limit: null, Offset: null } simple)
                    throw ExpansionSelect.Unsupported(profile, "quantifier.correlated-derived");
                foreach (var sort in simple.OrderBy)
                    SqlSemanticBuilder.RequireDuplicable(sort.Expression, "quantifier.correlated-derived", profile);
                if (simple.Projection.Any(p => QueryExpressions.ContainsAggregate(p.Expression) || QueryExpressions.ContainsWindow(p.Expression)))
                    throw ExpansionSelect.Unsupported(profile, "quantifier.correlated-derived");
                var local = ExpansionSelect.Locals(simple);
                if (!simple.Projection.Any(p => RefersTo(p.Expression, local)))
                    throw ExpansionSelect.Unsupported(profile, "quantifier.correlated-derived");
                compare = Compare([.. simple.Projection.Select(p => p.Expression)]);
                aggregateSource = simple with { OrderBy = [] };
            }
            SqlSemanticBuilder.RequireDuplicable(compare, "quantifier.duplicate-comparison", profile);
        }
        else
        {
            // Materialize one logical comparison column per RHS row. Neither the
            // source query nor the comparison AST is copied into each indicator.
            var item = new ProjectionItem(compare, names.Take("__korda_comparison"), ExpansionSelect.Bool);
            var comparisons = ExpansionSelect.Derived(ExpansionSelect.From(right, [item]), names.Take("__korda_comparisons"));
            aggregateSource = ExpansionSelect.From(comparisons, []);
            compare = ExpansionSelect.Column(comparisons.Relation, item);
        }
        var one = ExpansionSelect.Number(1);
        var zero = ExpansionSelect.Number(0);
        var not = new NotNode(compare);
        var anyTrue = Flag([new(compare, one)], zero);
        var anyFalse = Flag([new(not, one)], zero);
        // A nullable MariaDB row comparison requires branch fall-through:
        // its direct IS NULL predicate need not agree with boolean evaluation.
        var anyUnknown = Flag([new(compare, zero), new(not, zero)], one);
        var truth = SqlSemanticBuilder.QuantifiedTruth(node.Quantifier, anyTrue, anyFalse, anyUnknown);
        var result = new ProjectionItem(truth, names.Take("__korda_result"), ExpansionSelect.Bool);
        return new ScalarSubqueryNode(aggregateSource with { Projection = [result] }, ExpansionSelect.Bool, null);

        SqlNode Compare(ImmutableArray<SqlNode> values)
        {
            if (node.Left is not RowValueNode row) return new CompareNode(node.Comparison, node.Left, values[0]);
            var other = new RowValueNode(values, [.. projection.Select(p => p.Type)],
                [.. projection.Select(p => SqlSemanticBuilder.EffectiveConversion(p.Expression))]);
            return new RowCompareNode(node.Comparison, row, other);
        }

        SqlNode Flag(ImmutableArray<CaseBranchNode> branches, SqlNode fallback)
        {
            var flag = new CaseNode(CaseKind.Searched, null, branches, fallback, ExpansionSelect.Int, null);
            var max = new FunctionNode(FunctionId.Max, [flag], SqlTypes.NullableInt32.Descriptor, null, false);
            var emptyAsZero = new FunctionNode(FunctionId.Coalesce, [max, zero], ExpansionSelect.Int, null, false);
            return new CompareNode(ComparisonKind.Eq, emptyAsZero, one);
        }
    }

    private static ImmutableArray<ProjectionItem> Projection(QueryNode query)
    {
        while (query is SetNode set) query = set.Left;
        return ((SelectNode)query).Projection;
    }

    private static bool RefersTo(SqlNode expression, ImmutableHashSet<RelationId> relations) =>
        expression is ColumnNode column ? relations.Contains(column.Relation) :
        expression is not QueryNode && QueryExpressions.Children(expression).Any(n => RefersTo(n, relations));

    private static HashSet<RelationId> OuterReferences(QueryNode query)
    {
        var free = new HashSet<RelationId>();
        Visit(query, []);
        return free;

        void Visit(SqlNode node, ImmutableHashSet<RelationId> visible)
        {
            if (node is ColumnNode column && !visible.Contains(column.Relation)) free.Add(column.Relation);
            if (node is SelectNode select) visible = visible.Union(ExpansionSelect.Locals(select));
            foreach (var child in QueryExpressions.Children(node)) Visit(child, visible);
        }
    }
}
