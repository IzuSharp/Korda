using System.Collections.Immutable;

namespace Korda.Orm;

// Eliminate duplicates using the source columns' SQL types and collations, before encoding a positional row.
internal static class MultisetDistinctLowering
{
    internal static SelectNode Apply(SelectNode query, SqlProfile profile, ExpansionNames names)
    {
        var aggregates = query.Projection.Where(p => p.Expression is AggregateCallNode
            { Operation: AggregateId.MultisetAggDistinct }).ToArray();
        if (aggregates.Length != 1) return query;
        var item = aggregates[0];
        var aggregate = (AggregateCallNode)item.Expression;
        // A SELECT with no relation or filter has one input row. Removing DISTINCT here
        // preserves its positional values and their SQL types without duplicating any cell.
        if (query is { From: null, Joins.IsEmpty: true, Where: null, Having: null, GroupBy.IsEmpty: true,
                Windows.IsEmpty: true, Qualify: null, OmittedFrom: false, Projection.Length: 1 } &&
            aggregate.Filter is null && aggregate.WithinGroup.IsEmpty &&
            aggregate.Arguments.All(argument => argument is ParameterNode or LiteralNode))
            return query with { Projection = [item with { Expression = aggregate with { Operation = AggregateId.MultisetAgg, Distinct = false } }] };
        if (query.From is null || query.Having is not null || query.Qualify is not null || query.Windows.Length != 0 ||
            query.LockClause is not null || query.Seek is not null || query.Hint is not null || query.GroupByDistinct ||
            query.ViewAccess != default || query.OmittedFrom || query.Distinct.Kind == SelectDistinctKind.On ||
            query.GroupBy.Length != 0 && aggregate.Filter is not null)
            return query;

        var group = query.GroupBy;
        bool GroupKey(SqlNode node) => group.Any(key => QueryExpressions.Equivalent(key, node));
        if (group.Any(k => SqlSemanticBuilder.Unalias(k) is not ColumnNode) ||
            query.Projection.Any(p => !ReferenceEquals(p, item) && !GroupKey(p.Expression)) ||
            query.OrderBy.Any(s => !GroupKey(s.Expression)) ||
            profile.Family == DatabaseFamily.MariaDb && MultisetQueryWriter.HasOuterRelation(query))
            return query;

        if (!aggregate.WithinGroup.IsEmpty && (profile.Family != DatabaseFamily.MariaDb ||
            aggregate.WithinGroup.Any(s => s.Nulls != NullOrder.Unspecified ||
                !aggregate.Arguments.Any(a => QueryExpressions.Equivalent(a, s.Expression)))))
            return query;

        var shape = SqlSemanticBuilder.RequireCollectionShape(aggregate);
        if (aggregate.Arguments.Any(a => SqlSemanticBuilder.Unalias(a) is not ColumnNode) || shape.JsonMembers.Any(m =>
                m.Kind != ResultMemberKind.Scalar || m.LogicalType.Facets.Domain is not null ||
                m.LogicalType.Id.Value is not ("int16" or "int32" or "int64" or "text" or "boolean")))
            return query;

        var columns = new List<ProjectionItem>();
        var relation = RelationId.Allocate();
        ColumnNode Input(SqlNode node)
        {
            var column = (ColumnNode)SqlSemanticBuilder.Unalias(node);
            var projection = columns.Find(p => QueryExpressions.Equivalent(p.Expression, column));
            if (projection is null)
            {
                projection = new(column, names.Take("nested_key"), column.Type);
                columns.Add(projection);
            }
            return ExpansionSelect.Column(relation, projection);
        }
        var outerGroup = group.Select(k => (SqlNode)Input(k)).ToImmutableArray();
        var outerAggregate = aggregate with {
            Operation = AggregateId.MultisetAgg, Distinct = false, Filter = null,
            Arguments = [.. aggregate.Arguments.Select(a => (SqlNode)Input(a))],
            WithinGroup = [.. aggregate.WithinGroup.Select(s => s with { Expression = Input(s.Expression) })]
        };
        var projection = query.Projection.Select(p => p with {
            Expression = ReferenceEquals(p, item) ? outerAggregate : Input(p.Expression)
        }).ToImmutableArray();
        var order = query.OrderBy.Select(s => s with { Expression = Input(s.Expression) }).ToImmutableArray();
        var predicate = query.Where;
        if (aggregate.Filter is { } filter)
            predicate = predicate is null ? filter : new JunctionNode(BooleanKind.And, predicate, filter);
        var source = ExpansionSelect.From(query.From, [..columns], predicate) with {
            Joins = query.Joins, Distinct = new(SelectDistinctKind.Distinct, [])
        };
        return query with {
            From = new DerivedTableNode(source, relation, names.Take("nested_distinct_input")),
            Joins = [], Where = null, Projection = projection, GroupBy = outerGroup, OrderBy = order
        };
    }
}
