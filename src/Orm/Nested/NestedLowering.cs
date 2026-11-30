namespace Korda.Orm;

// jOOQ 3.21.10 Multiset and Records.mapping, commit 3c58109e7ab69772de75e640852935ee7e284177.
// The renderer owns SQL traversal. This transform changes the physical result projection only.
internal static class NestedLowering
{
    internal static SqlNode Lower(SqlNode root, SqlProfile profile) => root switch
    {
        SelectNode { NestedResult: null } select when NestedProjectionLowering.ContainsNested(select.Projection)
            => LowerSelect(select, profile),
        SetNode set => LowerSet(set, profile),
        ReturningProjectionNode { NestedResult: null } returning when NestedProjectionLowering.ContainsNested(returning.Items)
            => LowerReturning(returning, profile),
        InsertNode { Returning: { } ret } insert => insert with { Returning = (ReturningProjectionNode)Lower(ret, profile) },
        UpdateNode { Returning: { } ret } update => update with { Returning = (ReturningProjectionNode)Lower(ret, profile) },
        DeleteNode { Returning: { } ret } delete => delete with { Returning = (ReturningProjectionNode)Lower(ret, profile) },
        MergeNode { Returning: { } ret } merge => merge with { Returning = (ReturningProjectionNode)Lower(ret, profile) },
        _ => root
    };

    private static SelectNode LowerSelect(SelectNode select, SqlProfile profile)
    {
        var (items, shape) = new NestedProjectionLowering(profile, select.Projection).BuildShape();
        return select with { Projection = items, NestedResult = shape };
    }

    private static ReturningProjectionNode LowerReturning(ReturningProjectionNode returning, SqlProfile profile)
    {
        var (items, shape) = new NestedProjectionLowering(profile, returning.Items).BuildShape();
        return returning with { Items = items, NestedResult = shape };
    }

    private static SetNode LowerSet(SetNode set, SqlProfile profile)
    {
        var left = (QueryNode)Lower(set.Left, profile);
        var right = (QueryNode)Lower(set.Right, profile);
        var first = Output(left);
        var second = Output(right);
        if (first is null && second is null) return set;
        if (first is null || second is null)
            throw new KordaOrmException("KORM-QUERY-002", "Nested.Set", "The set operands have different nested result layouts.");
        RelationalShape.RequireCompatible(first, second, "Nested.Set", matchNames: false);
        return set with { Left = left, Right = right };
    }

    private static ResultShape? Output(QueryNode query)
    {
        while (query is SetNode set) query = set.Left;
        return (query as SelectNode)?.NestedResult;
    }
}
