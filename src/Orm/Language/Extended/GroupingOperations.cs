// jOOQ 3.21.10 grouping grammar, adapted to immutable typed C# construction.
// Source: org.jooq.impl.{DSL,EmptyGroupingSet,Rollup,Cube,GroupingSets}, Apache-2.0.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An immutable scalar or structural GROUP BY item.</summary>
public sealed class GroupField : IGroupField
{
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }

    internal GroupField(SqlNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

public static partial class Sql
{
    /// <summary>Declares a grand-total grouping set with no keys.</summary>
    public static GroupField EmptyGroupingSet() => new(SqlSemanticBuilder.Grouping(GroupingKind.Empty, [[]]), ParameterValues.Empty);

    /// <summary>Declares successive subtotal levels in field order.</summary>
    public static GroupField Rollup(params IField[] fields) => GroupingOperations.SingleKeys(GroupingKind.Rollup, fields);

    /// <summary>Groups each scalar or composite row key as one ROLLUP dimension.</summary>
    public static GroupField Rollup(params IFieldOrRow[] fields) => GroupingOperations.CompositeKeys(GroupingKind.Rollup, fields);

    /// <summary>Declares the power set of the specified grouping keys.</summary>
    public static GroupField Cube(params IField[] fields) => GroupingOperations.SingleKeys(GroupingKind.Cube, fields);

    /// <summary>Groups each scalar or composite row key as one CUBE dimension.</summary>
    public static GroupField Cube(params IFieldOrRow[] fields) => GroupingOperations.CompositeKeys(GroupingKind.Cube, fields);

    /// <summary>Declares one independent grouping set for each field.</summary>
    public static GroupField GroupingSets(params IField[] fields) => GroupingOperations.SingleKeys(GroupingKind.GroupingSets, fields);

    /// <summary>Declares explicit grouping sets, preserving empty sets and duplicate sets.</summary>
    public static GroupField GroupingSets(params IField[][] sets) => GroupingOperations.Create(GroupingKind.GroupingSets, sets);

    /// <summary>Declares explicit grouping sets from ordered collections of fields.</summary>
    public static GroupField GroupingSets(params IReadOnlyCollection<IField>[] sets) => GroupingOperations.Create(GroupingKind.GroupingSets, sets);

    /// <summary>Projects the integer grouping indicator of this key in its current grouping set.</summary>
    public static Field<int> Grouping(IField key)
    {
        var field = QueryProjection.Payload(key);
        return new(SqlTypes.Int32, SqlSemanticBuilder.GroupingIndicator(field.Node), field.Captured);
    }
}

/// <summary>Applies structural grouping items to an immutable SELECT.</summary>
public static class GroupingOperations
{
    /// <summary>Replaces the grouping clause and preserves duplicate grouping sets.</summary>
    public static Query<T> GroupBy<T>(this Query<T> query, params IGroupField[] items) =>
        WithGroups(query, items, append: false, distinct: false);

    /// <summary>Replaces the grouping clause with the supplied sequence of fields and grouping items.</summary>
    public static Query<T> GroupBy<T>(this Query<T> query, IReadOnlyCollection<IGroupField> items) =>
        WithGroups(query, items, append: false, distinct: false);

    /// <summary>Replaces the grouping clause and removes duplicate grouping sets, before grouping the input.</summary>
    public static Query<T> GroupByDistinct<T>(this Query<T> query, params IGroupField[] items) =>
        WithGroups(query, items, append: false, distinct: true);

    /// <summary>Groups by the distinct grouping sets in this ordered collection.</summary>
    public static Query<T> GroupByDistinct<T>(this Query<T> query, IReadOnlyCollection<IGroupField> items) =>
        WithGroups(query, items, append: false, distinct: true);

    /// <summary>Returns a query with additional grouping items in declaration order.</summary>
    public static Query<T> AddGroupBy<T>(this Query<T> query, params IGroupField[] items) =>
        WithGroups(query, items, append: true, distinct: false);

    /// <summary>Appends a collection of grouping items to this query.</summary>
    public static Query<T> AddGroupBy<T>(this Query<T> query, IReadOnlyCollection<IGroupField> items) =>
        WithGroups(query, items, append: true, distinct: false);

    /// <summary>Changes whether duplicate grouping sets are eliminated.</summary>
    public static Query<T> WithGroupByDistinct<T>(this Query<T> query, bool distinct) =>
        QueryOperations.Replace(query, SqlSemanticBuilder.GroupDistinct(query.Node, distinct));

    /// <summary>Reads the current grouping items in order for inspection or reuse in another query.</summary>
    public static ImmutableArray<IGroupField> GetGroupBy<T>(this Query<T> query)
    {
        var keys = SqlSemanticBuilder.GroupFields(query.Node);
        return [.. keys.Select(key => (IGroupField)new GroupField(key, query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(key))))];
    }

    /// <summary>Reads whether the SELECT eliminates duplicate grouping sets.</summary>
    public static bool GetGroupByDistinct<T>(this Query<T> query) =>
        SqlSemanticBuilder.GroupDistinctMode(query.Node);

    /// <summary>Replaces the entire grouping list and preserves the DISTINCT flag. An empty list clears the clause.</summary>
    public static Query<T> WithGroupBy<T>(this Query<T> query, IReadOnlyCollection<IGroupField> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var distinct = query.GetGroupByDistinct();
        if (items.Count == 0)
            return ReplaceGrouping(query, SqlSemanticBuilder.ReplaceGroupItems(query.Node, [], distinct), ParameterValues.Empty);
        return WithGroups(query, items, append: false, distinct);
    }

    private static Query<T> WithGroups<T>(Query<T> query, IEnumerable<IGroupField> items, bool append, bool distinct)
    {
        ArgumentNullException.ThrowIfNull(items);
        var keys = ImmutableArray.CreateBuilder<SqlNode>();
        var captures = ParameterValues.Empty;
        foreach (var item in items)
        {
            var (node, values) = item switch
            {
                GroupField g => (g.Node, g.Captured),
                IFieldPayload f => (f.Node, f.Captured),
                _ => throw Diagnostics.Argument("KORM-QUERY-002", nameof(items), "Expected a SQL grouping item.")
            };
            keys.Add(node);
            captures = ParameterValues.MergeCaptured(captures, values);
        }
        var next = SqlSemanticBuilder.GroupItems(query.Node, keys.ToImmutable(), append, distinct);
        return append ? QueryOperations.Replace(query, next, captures) : ReplaceGrouping(query, next, captures);
    }

    internal static Query<T> ReplaceGrouping<T>(Query<T> query, SelectNode next, ParameterValues captures)
    {
        var retained = ((SelectNode)query.Node).GroupBy.IsEmpty ? query.Captured :
            query.Captured.SelectCaptured(QueryExpressions.CapturedSlots(next with { GroupBy = [] }));
        return QueryOperations.Replace(query, next, captures, retained);
    }

    internal static GroupField CompositeKeys(GroupingKind kind, IFieldOrRow[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var groups = ImmutableArray.CreateBuilder<ImmutableArray<SqlNode>>(fields.Length);
        var captures = ParameterValues.Empty;
        foreach (var item in fields)
        {
            switch (item)
            {
                case IFieldPayload field:
                    groups.Add([field.Node]);
                    captures = ParameterValues.MergeCaptured(captures, field.Captured);
                    break;
                case IRowPayload row:
                    groups.Add(row.Node.Items);
                    captures = ParameterValues.MergeCaptured(captures, row.Captured);
                    break;
                default: throw Diagnostics.Argument("KORM-QUERY-002", nameof(fields), "Expected a SQL field or row.");
            }
        }
        return new(SqlSemanticBuilder.Grouping(kind, groups.MoveToImmutable()), captures);
    }

    internal static GroupField SingleKeys(GroupingKind kind, IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return Create(kind, fields.Select(field => new[] { field }));
    }

    internal static GroupField Create(GroupingKind kind, IEnumerable<IEnumerable<IField>> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        var groups = ImmutableArray.CreateBuilder<ImmutableArray<SqlNode>>();
        var captures = ParameterValues.Empty;
        foreach (var set in sets)
        {
            ArgumentNullException.ThrowIfNull(set);
            var items = ImmutableArray.CreateBuilder<SqlNode>();
            foreach (var field in set)
            {
                var payload = QueryProjection.Payload(field);
                items.Add(payload.Node);
                captures = ParameterValues.MergeCaptured(captures, payload.Captured);
            }
            groups.Add(items.ToImmutable());
        }
        return new(SqlSemanticBuilder.Grouping(kind, groups.ToImmutable()), captures);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static SelectNode GroupItems(QueryNode query, ImmutableArray<SqlNode> items, bool append, bool distinct)
    {
        var select = QueryOperations.RequireSelect(query, "GroupBy");
        // Explicitly adding no keys appends one grand-total grouping set, even to a nonempty list.
        if (items.IsEmpty) items = [Grouping(GroupingKind.Empty, [[]])];
        else if (items.Any(node => node is LiteralNode { IsOmittedField: true }))
        {
            items = [.. items.Where(node => node is not LiteralNode { IsOmittedField: true })];
            if (items.IsEmpty) return append ? select : ReplaceGroupItems(select, [], false);
        }
        var keys = append ? select.GroupBy.AddRange(items) : items;
        return ReplaceGroupItems(select, keys, append ? select.GroupByDistinct : distinct);
    }

    internal static SelectNode ReplaceGroupItems(QueryNode query, ImmutableArray<SqlNode> keys, bool distinct) =>
        GroupBy(query, keys) with { GroupByDistinct = distinct };

    internal static ImmutableArray<SqlNode> GroupFields(QueryNode query) =>
        QueryOperations.RequireSelect(query, "GetGroupBy").GroupBy;

    internal static bool GroupDistinctMode(QueryNode query) =>
        QueryOperations.RequireSelect(query, "GetGroupByDistinct").GroupByDistinct;

    internal static SelectNode GroupDistinct(QueryNode query, bool distinct) =>
        QueryOperations.RequireSelect(query, "GroupByDistinct") with { GroupByDistinct = distinct };

    internal static GroupingNode Grouping(GroupingKind kind, ImmutableArray<ImmutableArray<SqlNode>> sets)
    {
        if (sets.IsDefaultOrEmpty || sets.Any(set => set.IsDefault || set.Any(item => item is null))
            || (kind == GroupingKind.Empty && (sets.Length != 1 || !sets[0].IsEmpty))
            || (kind is GroupingKind.Cube or GroupingKind.Rollup && sets.Any(set => set.IsEmpty)))
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(sets), "Invalid grouping-set shape.");
        return new(kind, sets);
    }

    internal static FunctionNode GroupingIndicator(SqlNode key) =>
        Function(FunctionId.Grouping, [key], SqlTypes.Int32.Descriptor, null, false);
}
