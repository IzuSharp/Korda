using System.Collections.Immutable;

namespace Korda.Orm;

// jOOQ 3.21.10 SelectQueryImpl uses a ranking layer for WITH TIES. For PERCENT,
// count the entire selected block before applying OFFSET (Oracle SQL Reference, row_limiting_clause).
internal static class FetchPageLowering
{
    internal static QueryNode Apply(QueryNode node, SqlProfile profile)
    {
        bool percent = node is SelectNode { LimitPercent: true } or SetNode { LimitPercent: true };
        bool ties = node is SelectNode { LimitWithTies: true } or SetNode { LimitWithTies: true };
        if (!percent && !ties) return node;
        SqlSemanticBuilder.Fetch(node, percent, ties);
        if (ties && profile.Family == DatabaseFamily.PostgreSql && node is SelectNode { LockClause.Wait: LockWait.SkipLocked })
            throw ExpansionSelect.Unsupported(profile, "fetch.ties-skip-locked");
        if (!percent && profile.Family is DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb)
            return node;
        SelectModifierWriter.RequireMovable(node, profile);
        var select = SqlSemanticBuilder.ResolvePositions(node is SetNode set ? SqlSemanticBuilder.WrapSet(set) : (SelectNode)node);
        if (select.LockClause is not null) throw ExpansionSelect.Unsupported(profile, "fetch.lock-through-derived");

        var names = new ExpansionNames(select);
        var inputId = RelationId.Allocate();
        var rankedId = RelationId.Allocate();
        var items = select.Projection.ToBuilder();
        var order = select.OrderBy.Select(key => key with { Expression = SortInput(key.Expression) }).ToImmutableArray();
        var input = select with { Projection = items.ToImmutable(), Limit = null, Offset = null, LimitPercent = false,
            ViewAccess = ViewAccess.Default, LimitWithTies = false, OrderBy = select.Distinct.Kind == SelectDistinctKind.On ? select.OrderBy : [], Ctes = [] };
        var source = new DerivedTableNode(input, inputId, names.Take("__korda_page_input"));
        var visible = select.Projection.Select(p => p with { Expression = ExpansionSelect.Column(inputId, p) }).ToImmutableArray();
        var rankedItems = visible.ToBuilder();
        var number = AddWindow(new FunctionNode(FunctionId.RowNumber, [], ExpansionSelect.Long, null, false), order, "__korda_position");
        var boundary = ties
            ? AddWindow(new FunctionNode(FunctionId.Rank, [], ExpansionSelect.Long, null, false), order, "__korda_peer")
            : number;
        var limit = QueryTailWriter.Constrain(select.Limit!, percent);
        SqlNode count = limit;
        if (percent)
        {
            var total = AddWindow(new AggregateCallNode(AggregateId.Count, [], false, null, [], ExpansionSelect.Long, null), [], "__korda_count");
            // Split into quotient and remainder before multiplying so Int64.MaxValue at 100% remains exact.
            var whole = Math(ArithmeticKind.Multiply, Math(ArithmeticKind.IntegerDivide, total, Number(100)), limit);
            var remainder = Math(ArithmeticKind.Multiply, Math(ArithmeticKind.Modulo, total, Number(100)), limit);
            count = Math(ArithmeticKind.Add, whole, Math(ArithmeticKind.IntegerDivide, Math(ArithmeticKind.Add, remainder, Number(99)), Number(100)));
        }

        SqlNode relative = boundary;
        SqlNode predicate = new CompareNode(ComparisonKind.Gt, limit, Number(0));
        if (select.Offset is { } rawOffset)
        {
            var offset = QueryTailWriter.Constrain(rawOffset);
            // A peer group may start before OFFSET. Clamp before subtracting so MySQL unsigned ranks never underflow.
            var skipped = new CaseNode(CaseKind.Searched, null, [new(new CompareNode(ComparisonKind.Lt, boundary, offset), boundary)],
                offset, ExpansionSelect.Long, null);
            relative = Math(ArithmeticKind.Subtract, boundary, skipped);
            predicate = new JunctionNode(BooleanKind.And, predicate, new CompareNode(ComparisonKind.Gt, number, offset));
        }
        predicate = new JunctionNode(BooleanKind.And, predicate, new CompareNode(ComparisonKind.Le, relative, count));
        var ranked = ExpansionSelect.From(source, rankedItems.ToImmutable());
        var relation = new DerivedTableNode(ranked, rankedId, names.Take("__korda_page_ranked"));
        return ExpansionSelect.From(relation, [.. visible.Select(item => item with { Expression = ExpansionSelect.Column(rankedId, item) })], predicate)
            with { ViewAccess = select.ViewAccess, Ctes = select.Ctes, OrderBy = [new(number, SortDirection.Ascending, NullOrder.Unspecified)] };

        SqlNode SortInput(SqlNode key)
        {
            var underlying = SqlSemanticBuilder.Unalias(key);
            SqlSemanticBuilder.RequireDuplicable(underlying, "fetch.unstable-order", profile);
            var item = items.FirstOrDefault(p => key is AliasNode alias && alias.Alias == p.Alias ||
                QueryExpressions.Equivalent(p.Expression, underlying));
            if (item is null)
            {
                if (select.Distinct.Kind == SelectDistinctKind.Distinct)
                    throw ExpansionSelect.Unsupported(profile, "fetch.nonprojected-distinct-order");
                var type = SqlSemanticBuilder.RelationalFieldType(underlying) ?? throw ExpansionSelect.Unsupported(profile, "fetch.order-type");
                item = new(underlying, names.Take("__korda_fetch_order"), type);
                items.Add(item);
            }
            return ExpansionSelect.Column(inputId, item);
        }

        ColumnNode AddWindow(SqlNode function, ImmutableArray<SortNode> sort, string stem)
        {
            var value = new OverNode(function, new WindowNode([], sort, null), null, ExpansionSelect.Long, null);
            var item = new ProjectionItem(value, names.Take(stem), ExpansionSelect.Long);
            rankedItems.Add(item);
            return ExpansionSelect.Column(rankedId, item);
        }
    }

    private static LiteralNode Number(long value) => new(new TypedLiteral.IntegerValue(value), ExpansionSelect.Long);
    private static ArithmeticNode Math(ArithmeticKind kind, SqlNode left, SqlNode right) =>
        new(kind, left, right, ExpansionSelect.Long, null);
}
