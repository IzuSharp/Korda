using System.Collections.Immutable;

namespace Korda.Orm;

// Independent C# adaptation of jOOQ AbstractAggregateFunction and OrderedAggregateFunction,
// Apache-2.0, commit 3c58109e7ab69772de75e640852935ee7e284177.
/// <summary>Specifies ordered arguments and input filtering on SQL aggregates.</summary>
public static class AggregateModifierOperations
{
    /// <summary>Includes an aggregate input when its SQL predicate is TRUE.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> value, Condition condition) =>
        new(value.Type, SqlSemanticBuilder.FilterAggregate(value.Node, condition.Node),
            ParameterValues.MergeCaptured(value.Captured, condition.Captured));

    /// <summary>Filters the input with the conjunction of the supplied SQL conditions.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> value, params Condition[] conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        if (conditions.Length == 0) throw SqlSemanticBuilder.InvalidAggregate("A filter requires a condition.");
        var test = conditions[0];
        for (int i = 1; i < conditions.Length; i++) test = test.And(conditions[i]);
        return value.FilterWhere(test);
    }

    /// <summary>Specifies the row ordering used by an ordered or hypothetical set aggregate.</summary>
    public static Field<T> WithinGroupOrderBy<T>(this Field<T> value, params SortField[] fields) =>
        Ordered(value, fields, true);

    /// <summary>Specifies input ordering for a collection or string aggregate.</summary>
    public static Field<T> OrderBy<T>(this Field<T> value, params SortField[] fields) =>
        Ordered(value, fields, false);

    /// <summary>Uses order keys from a single-pass enumerable.</summary>
    public static Field<T> OrderBy<T>(this Field<T> value, IEnumerable<SortField> fields) =>
        Ordered(value, fields.ToArray(), false);

    /// <summary>Declares ordered-set sort keys from a single-pass enumerable.</summary>
    public static Field<T> WithinGroupOrderBy<T>(this Field<T> value, IEnumerable<SortField> fields) =>
        Ordered(value, fields.ToArray(), true);

    /// <summary>Uses the conjunction of conditions yielded by the input.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> value, IEnumerable<Condition> conditions) =>
        FilterWhere(value, conditions.ToArray());

    /// <summary>Includes rows whose Boolean field is TRUE.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> value, Field<bool> condition) =>
        FilterWhere(value, new Condition(condition.Node, condition.Captured));

    /// <summary>Includes rows whose nullable Boolean field is TRUE.</summary>
    public static Field<T> FilterWhere<T>(this Field<T> value, Field<bool?> condition) =>
        FilterWhere(value, new Condition(condition.Node, condition.Captured));

    /// <summary>Sets a GROUP_CONCAT separator, retaining its captured operand.</summary>
    public static Field<string?> Separator(this Field<string?> value, Field<string> separator)
    {
        var node = SqlSemanticBuilder.AsAggregate(value.Node);
        if (node.Operation != AggregateId.GroupConcat || node.Arguments.Length != 1)
            throw SqlSemanticBuilder.InvalidAggregate("GROUP_CONCAT accepts a single separator.");
        if (separator.TypeDescriptor.Id.Value != "text") throw SqlSemanticBuilder.UnsupportedType("GroupConcat.Separator");
        return new(value.Type, node with { Arguments = node.Arguments.Add(separator.Node) },
            ParameterValues.MergeCaptured(value.Captured, separator.Captured));
    }

    /// <summary>Captures the separator used by GROUP_CONCAT.</summary>
    public static Field<string?> Separator(this Field<string?> value, string separator) =>
        Separator(value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Uses an explicit text parameter for the GROUP_CONCAT separator.</summary>
    public static Field<string?> Separator(this Field<string?> value, Param<string> separator) =>
        Separator(value, ExpressionOperand.Parameter(separator));

    private static Field<T> Ordered<T>(Field<T> value, SortField[] fields, bool withinGroup)
    {
        if (!withinGroup && value.Node is OverNode { InlineWindow: not null } or WindowCallNode { InlineWindow: not null })
            return value.WithWindowSpecification(value.GetWindowSpecification()!.OrderBy(fields));
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Length > 0)
        {
            fields = PreferenceSort.Present(fields);
            if (fields.Length == 0) return value;
        }
        var order = ImmutableArray.CreateBuilder<SortNode>(fields.Length);
        var captured = value.Captured;
        foreach (var field in fields)
        {
            if (field is null || !Enum.IsDefined(field.Nulls) || !Enum.IsDefined(field.Direction))
                throw SqlSemanticBuilder.InvalidAggregate("Each order key must declare a valid direction and NULL policy.");
            var payload = QueryProjection.Payload(field.Field);
            order.Add(new(payload.Node, field.Direction, field.Nulls));
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        return new(value.Type, SqlSemanticBuilder.OrderAggregate(value.Node, order.MoveToImmutable(), withinGroup), captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static KordaOrmException InvalidAggregate(string detail) => new("KORM-QUERY-004", "Aggregate", detail);

    internal static AggregateCallNode AsAggregate(SqlNode source) => source switch
    {
        AggregateCallNode aggregate => aggregate,
        FunctionNode fn => AggregateCall(fn.Function switch
        {
            FunctionId.Count => AggregateId.Count, FunctionId.Sum => AggregateId.Sum,
            FunctionId.Avg => AggregateId.Avg, FunctionId.Min => AggregateId.Min, FunctionId.Max => AggregateId.Max,
            _ => throw InvalidAggregate("The receiver is not an aggregate.")
        }, fn.Arguments, fn.Distinct, null, [], fn.ResultType, fn.ConversionId),
        _ => throw InvalidAggregate("The receiver is not an aggregate.")
    };

    internal static AggregateCallNode FilterAggregate(SqlNode source, SqlNode filter)
    {
        var node = AsAggregate(source);
        if (node.Filter is not null) throw InvalidAggregate("An aggregate may have only one FILTER clause.");
        return node with { Filter = filter };
    }

    internal static bool Hypothetical(AggregateId id) =>
        id is AggregateId.Rank or AggregateId.DenseRank or AggregateId.PercentRank or AggregateId.CumeDist;

    internal static bool Percentile(AggregateId id) => id is AggregateId.PercentileCont or AggregateId.PercentileDisc
        or AggregateId.ApproxPercentileCont or AggregateId.ApproxPercentileDisc;

    internal static bool Concatenating(AggregateId id) => id is AggregateId.ListAgg or AggregateId.BinaryListAgg
        or AggregateId.GroupConcat or AggregateId.StringAgg;

    internal static AggregateCallNode OrderAggregate(SqlNode source, ImmutableArray<SortNode> order, bool withinGroup)
    {
        var node = AsAggregate(source);
        if (order.IsDefaultOrEmpty || !node.WithinGroup.IsEmpty)
            throw InvalidAggregate("Each ordered aggregate must declare its nonempty key list once.");
        bool orderedSet = Percentile(node.Operation) || Hypothetical(node.Operation) || node.Operation == AggregateId.Mode;
        bool collection = Concatenating(node.Operation) || node.Operation is AggregateId.ArrayAgg or AggregateId.ArrayAggDistinct
            or AggregateId.MultisetAgg or AggregateId.MultisetAggDistinct
            or AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg or AggregateId.Xmlagg or AggregateId.MaxBy or AggregateId.MinBy;
        if (withinGroup ? !(orderedSet || Concatenating(node.Operation)) : !(collection || orderedSet))
            throw InvalidAggregate("This aggregate has no ORDER BY modifier.");
        if (Percentile(node.Operation) && order.Length != 1)
            throw InvalidAggregate("A percentile requires one ordered input.");
        if (Hypothetical(node.Operation))
        {
            if (order.Length != node.Arguments.Length)
                throw InvalidAggregate("The hypothetical row and WITHIN GROUP keys must have matching degrees.");
            for (int i = 0; i < order.Length; i++)
                RequireMatch(RelationalFieldType(node.Arguments[i])!, RelationalFieldType(order[i].Expression)!,
                    "WithinGroup.Order", allowNullablePair: true);
        }
        return node with { WithinGroup = order };
    }
}
