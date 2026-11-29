using System.Collections.Immutable;

namespace Korda.Orm;

internal sealed record NestedRowNode(ImmutableArray<ProjectionItem> Items,
    NestedShapeDescriptor Shape) : SqlNode(NodeKind.NestedRow)
{
    public ImmutableArray<ProjectionItem> Items { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Items);
}
internal sealed record NestedOptionalRowNode(ImmutableArray<ProjectionItem> Items,
    SqlNode? PresenceKey, NestedShapeDescriptor Shape) : SqlNode(NodeKind.NestedOptionalRow)
{
    public ImmutableArray<ProjectionItem> Items { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Items);
}
internal sealed record NestedMultisetNode(QueryNode Query, ImmutableArray<SortNode> Order,
    bool Ordered, NestedShapeDescriptor Shape) : SqlNode(NodeKind.NestedMultiset)
{
    public ImmutableArray<SortNode> Order { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Order);
}
