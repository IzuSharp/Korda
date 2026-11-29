using System.Collections.Immutable;

namespace Korda.Orm;

// A placeholder is an index into Children. TextSegments always has one more
// element than Slots, including empty segments at the beginning or end.
internal sealed record SqlFragmentNode(SqlProfile Profile, ImmutableArray<string> TextSegments,
    ImmutableArray<int> Slots, ImmutableArray<SqlNode> Children, SqlTypeDescriptor? ResultType)
    : SqlNode(NodeKind.SqlFragment)
{
    internal bool HasResultQueryRole { get; init; }
    public ImmutableArray<string> TextSegments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(TextSegments);
    public ImmutableArray<int> Slots { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Slots);
    public ImmutableArray<SqlNode> Children { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Children);
}

internal sealed record SqlFragmentTableNode(SqlFragmentNode Fragment, RelationId Relation, string Alias, ResultShape Shape)
    : SqlNode(NodeKind.SqlFragmentTable);

internal sealed record SqlFragmentQueryNode(SqlFragmentNode Fragment, RelationId OutputRelation, ResultShape Shape)
    : QueryNode(NodeKind.SqlFragmentQuery);
