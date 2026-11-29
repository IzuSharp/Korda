// jOOQ 3.21.10 grouping grammar, adapted to immutable typed C# construction.
// Source: org.jooq.impl.{DSL,EmptyGroupingSet,Rollup,Cube,GroupingSets}, Apache-2.0.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A structural GROUP BY item containing ordered grouping sets.</summary>
public sealed class GroupField
{
    internal GroupingNode Node { get; }
    internal ParameterValues Captured { get; }

    internal GroupField(GroupingNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

public static partial class Sql
{
    /// <summary>Declares a grand-total grouping set with no keys.</summary>
    public static GroupField EmptyGroupingSet() => new(SqlSemanticBuilder.Grouping(GroupingKind.Empty, [[]]), ParameterValues.Empty);

    /// <summary>Declares successive subtotal levels in field order.</summary>
    public static GroupField Rollup(params IField[] fields) => GroupingOperations.SingleKeys(GroupingKind.Rollup, fields);

    /// <summary>Declares the power set of the specified grouping keys.</summary>
    public static GroupField Cube(params IField[] fields) => GroupingOperations.SingleKeys(GroupingKind.Cube, fields);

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
    /// <summary>Replaces the query's grouping clause with the given grouping items.</summary>
    public static Query<T> GroupBy<T>(this Query<T> query, GroupField first, params GroupField[] rest)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(rest);
        var groups = ImmutableArray.CreateBuilder<SqlNode>(1 + rest.Length);
        groups.Add(first.Node);
        var captures = first.Captured;
        foreach (var group in rest)
        {
            ArgumentNullException.ThrowIfNull(group);
            groups.Add(group.Node);
            captures = ParameterValues.MergeCaptured(captures, group.Captured);
        }
        return QueryOperations.Replace(query, SqlSemanticBuilder.GroupBy(query.Node, groups.MoveToImmutable()), captures);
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
