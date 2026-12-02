using System.Collections.Immutable;

namespace Korda.Orm;

// Source: jOOQ 3.21.10 SelectQueryImpl.getSeekCondition. Expand mixed-direction
// keys lexicographically; NULL-safe prefix equality preserves nullable sort keys.
internal static class SeekLowering
{
    internal static SelectNode Lower(SelectNode select, SqlProfile profile)
    {
        if (select.Seek is not { } seek) return select;
        if (select.OrderBy.Length != seek.Keys.Length || !SqlSemanticBuilder.SameSeekOrder(select.OrderBy, seek.Order))
            throw new KordaOrmException("KORM-QUERY-002", "Seek", "ORDER BY changed after keyset pagination was specified.");

        // Windowing, aggregation and DISTINCT precede pagination. Preserve those
        // phases inside a derived relation before applying the seek predicate.
        var complex = !select.GroupBy.IsEmpty || select.Having is not null || select.Qualify is not null ||
            select.Distinct.Kind != SelectDistinctKind.All ||
            select.Projection.Any(p => QueryExpressions.ContainsWindow(p.Expression) || QueryExpressions.ContainsAggregate(p.Expression));
        if (!complex)
        {
            var where = Predicate(select.OrderBy, seek.Keys);
            return select with { Seek = null, Where = select.Where is null ? where : new JunctionNode(BooleanKind.And, select.Where, where) };
        }
        SelectModifierWriter.RequireMovable(select, profile);
        if (select.LockClause is not null) throw ExpansionSelect.Unsupported(profile, "seek.lock-through-derived");
        var names = new ExpansionNames(select);
        var relation = RelationId.Allocate();
        var items = select.Projection.ToBuilder();
        var order = select.OrderBy.Select(sort => sort with { Expression = Project(sort.Expression) }).ToImmutableArray();
        var keys = seek.Keys.Select(value => QueryExpressions.Children(value).Any() || value is ColumnNode ?
            Project(value) : value).ToImmutableArray();
        var inner = select with { Projection = items.ToImmutable(), Seek = null, Ctes = [], Limit = null, Offset = null, ViewAccess = ViewAccess.Default, LimitPercent = false, LimitWithTies = false,
            OrderBy = select.Distinct.Kind == SelectDistinctKind.On ? select.OrderBy : [] };
        var visible = select.Projection.Select(p => p with { Expression = ExpansionSelect.Column(relation, p) }).ToImmutableArray();
        var derived = new DerivedTableNode(inner, relation, names.Take("__korda_page"));
        return ExpansionSelect.From(derived, visible, Predicate(order, keys)) with
        { OrderBy = order, Ctes = select.Ctes, Limit = select.Limit, Offset = select.Offset,
            ViewAccess = select.ViewAccess, LimitPercent = select.LimitPercent, LimitWithTies = select.LimitWithTies };

        SqlNode Project(SqlNode value)
        {
            var original = SqlSemanticBuilder.Unalias(value);
            var item = items.FirstOrDefault(p => QueryExpressions.Equivalent(p.Expression, original) ||
                value is AliasNode a && p.Alias == a.Alias && ReferenceEquals(a.Expression, p.Expression));
            if (item is null)
            {
                if (select.Distinct.Kind == SelectDistinctKind.Distinct)
                    throw ExpansionSelect.Unsupported(profile, "seek.nonprojected-distinct-key");
                var type = SqlSemanticBuilder.RelationalFieldType(value) ??
                    throw ExpansionSelect.Unsupported(profile, "seek.unknown-key-type");
                item = new(value, names.Take("__korda_seek"), type);
                items.Add(item);
            }
            return ExpansionSelect.Column(relation, item);
        }

        SqlNode Predicate(ImmutableArray<SortNode> sort, ImmutableArray<SqlNode> values)
        {
            var equalResult = new TruthNode(seek.Inclusive);
            if (profile.Family == DatabaseFamily.Sqlite && sort.Length > 1)
            {
                // Nested lexicographic predicates overflow SQLite's parser stack at ordinary fixed degrees.
                // A searched CASE visits the same comparisons in key order and stops at the first difference.
                var branches = ImmutableArray.CreateBuilder<CaseBranchNode>(2 * sort.Length);
                for (int i = 0; i < sort.Length; i++)
                {
                    var (ahead, equal) = CompareKey(i);
                    branches.Add(new(ahead, new TruthNode(true)));
                    branches.Add(new(new NotNode(equal), new TruthNode(false)));
                }
                return new CaseNode(CaseKind.Searched, null, branches.MoveToImmutable(), equalResult, SqlTypes.Boolean.Descriptor, null);
            }
            SqlNode tail = equalResult;
            for (int i = sort.Length - 1; i >= 0; i--)
            {
                var (ahead, equal) = CompareKey(i);
                tail = new JunctionNode(BooleanKind.Or, ahead, new JunctionNode(BooleanKind.And, equal, tail));
            }
            return tail;

            (SqlNode Ahead, SqlNode Equal) CompareKey(int i)
            {
                var field = sort[i].Expression;
                var cursor = values[i];
                SqlSemanticBuilder.RequireDuplicable(field, "seek.duplicate-key", profile);
                SqlSemanticBuilder.RequireDuplicable(cursor, "seek.duplicate-key", profile);
                bool after = seek.Direction == SeekDirection.After;
                bool asc = sort[i].Direction != SortDirection.Descending;
                bool first = sort[i].Nulls switch
                {
                    NullOrder.First => true, NullOrder.Last => false,
                    _ => profile.Family == DatabaseFamily.PostgreSql ? !asc : asc
                };
                var comparison = new CompareNode(asc == after ? ComparisonKind.Gt : ComparisonKind.Lt, field, cursor);
                var crossNull = new JunctionNode(BooleanKind.And, new NullTestNode(field, first == after),
                    new NullTestNode(cursor, first != after));
                return (new JunctionNode(BooleanKind.Or, crossNull, comparison),
                    new CompareNode(ComparisonKind.IsNotDistinctFrom, field, cursor));
            }
        }
    }


}
