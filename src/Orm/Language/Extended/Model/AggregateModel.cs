using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads and replaces the typed operands of aggregate expressions.</summary>
public static partial class AggregateModel
{
    /// <summary>Reads the aggregate's current input filter, including absence.</summary>
    public static Condition? GetFilterWhere<T>(this Field<T> value)
    {
        var filter = SqlSemanticBuilder.AsAggregate(value.Node).Filter;
        return filter is null ? null : new(filter, ModelCaptures.From(value.Captured, [filter]));
    }

    /// <summary>Replaces or clears the aggregate's input filter.</summary>
    public static Field<T> WithFilterWhere<T>(this Field<T> value, Condition? filter)
    {
        var node = SqlSemanticBuilder.AsAggregate(value.Node) with { Filter = null };
        var retained = ModelCaptures.From(value.Captured, QueryExpressions.Children(node));
        return new(value.Type, node with { Filter = filter?.Node },
            ParameterValues.MergeCaptured(retained, filter?.Captured ?? ParameterValues.Empty));
    }

    /// <summary>Reads the immutable ordered-set or input sort list.</summary>
    public static ImmutableArray<SqlSortOperand> GetWithinGroupOrderBy<T>(this Field<T> value) =>
        [.. SqlSemanticBuilder.AsAggregate(value.Node).WithinGroup.Select(sort => new SqlSortOperand(sort, value.Captured))];

    /// <summary>Replaces or clears all aggregate sort keys in their supplied order.</summary>
    public static Field<T> WithWithinGroupOrderBy<T>(this Field<T> value, IEnumerable<SortField> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        var node = SqlSemanticBuilder.AsAggregate(value.Node) with { WithinGroup = [] };
        var cleared = new Field<T>(value.Type, node, ModelCaptures.From(value.Captured, QueryExpressions.Children(node)));
        var keys = order.ToArray();
        return keys.Length == 0 ? cleared : cleared.OrderBy(keys);
    }

    /// <summary>Reads the aggregate's DISTINCT modifier.</summary>
    public static bool GetAggregateDistinct<T>(this Field<T> value) => SqlSemanticBuilder.AsAggregate(value.Node).Distinct;

    /// <summary>Replaces DISTINCT for an aggregate whose source grammar has a DISTINCT switch.</summary>
    public static Field<T> WithAggregateDistinct<T>(this Field<T> value, bool distinct)
    {
        var node = SqlSemanticBuilder.AsAggregate(value.Node);
        if (node.Operation is not (AggregateId.Count or AggregateId.CountLarge or AggregateId.Min or AggregateId.Max or
            AggregateId.Avg or AggregateId.Sum or AggregateId.Product))
            throw SqlSemanticBuilder.InvalidAggregate("This aggregate has no replaceable DISTINCT modifier.");
        if (distinct && node.Arguments.IsEmpty) throw SqlSemanticBuilder.InvalidAggregate("COUNT DISTINCT needs a field.");
        return new(value.Type,node with { Distinct = distinct },value.Captured);
    }

    /// <summary>Reads all direct scalar arguments in their original order.</summary>
    public static ImmutableArray<SqlFieldOperand> GetAggregateFields<T>(this Field<T> value) =>
        ReadFields(SqlSemanticBuilder.AsAggregate(value.Node), value.Captured);

    internal static ImmutableArray<SqlFieldOperand> ReadFields(AggregateCallNode aggregate, ParameterValues captured) =>
        [.. aggregate.Arguments.Select(argument => new SqlFieldOperand(argument, captured))];

    /// <summary>Replaces the complete argument list of COUNT, a hypothetical-set aggregate or a multiset aggregate.</summary>
    public static Field<T> WithAggregateFields<T>(this Field<T> value, IEnumerable<IField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var node = SqlSemanticBuilder.AsAggregate(value.Node);
        if (node.Operation is AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct)
        {
            var (updated, replacements) = ReplaceCollectionFields(node, fields.ToArray());
            var retained = ModelCaptures.From(value.Captured, Extras(node));
            return new(value.Type, updated, ParameterValues.MergeCaptured(retained, replacements));
        }
        if (node.Operation is not (AggregateId.Count or AggregateId.CountLarge) && !SqlSemanticBuilder.Hypothetical(node.Operation))
            throw SqlSemanticBuilder.InvalidAggregate("This aggregate has no variable-degree argument list.");
        var inputs = fields.Select(QueryProjection.Payload).ToImmutableArray();
        if (inputs.IsEmpty) throw SqlSemanticBuilder.InvalidAggregate("The new row requires at least one field.");
        var fresh = node with { Arguments = [.. inputs.Select(i => i.Node)] };
        if (SqlSemanticBuilder.Hypothetical(node.Operation) && !node.WithinGroup.IsEmpty)
            fresh = SqlSemanticBuilder.OrderAggregate(fresh with { WithinGroup=[] }, node.WithinGroup, withinGroup:true);
        var captured = ModelCaptures.From(value.Captured, Extras(node));
        foreach (var input in inputs) captured = ParameterValues.MergeCaptured(captured,input.Captured);
        return new(value.Type,fresh,captured);
    }

    internal static (AggregateCallNode Node, ParameterValues Captured) ReplaceCollectionFields(AggregateCallNode node, IField[] fields)
    {
        var original = SqlSemanticBuilder.RequireCollectionShape(node);
        bool dynamic = node.ResultType.ClrIdentity == ClrTypeIdentity.FromRuntime(typeof(ImmutableArray<DynamicRecord>));
        var projection = dynamic ? Sql.SelectDynamic(fields).Projection :
            QueryProjection.Create<DynamicRecord>(fields, ordinalAliases: true);
        var items = QueryProjection.Items(projection);
        var shape = SqlSemanticBuilder.CollectionShape(items, original.MappingId, original.Budget);
        if (!dynamic && !shape.JsonMembers.Select(member => (member.Kind, member.LogicalType, member.Nested?.Id))
                .SequenceEqual(original.JsonMembers.Select(member => (member.Kind, member.LogicalType, member.Nested?.Id))))
            throw new KordaOrmException("KORM-TYPE-003", "MultisetAgg.Fields", "Replacement fields must preserve the typed collection element layout.");
        return (node with { Arguments = [.. items.Select(item => item.Expression)], CollectionShape = shape }, projection.Captured);
    }

    internal static IEnumerable<SqlNode> Extras(AggregateCallNode node)
    {
        if (node.Filter is not null) yield return node.Filter;
        foreach (var sort in node.WithinGroup) yield return sort.Expression;
    }
}
