using System.Collections.Immutable;

namespace Korda.Orm;

// A placeholder is an index into Children. TextSegments always has one more
// element than Slots, including empty segments at the beginning or end.
internal sealed record SqlFragmentNode(SqlProfile Profile, ImmutableArray<string> TextSegments,
    ImmutableArray<int> Slots, ImmutableArray<SqlNode> Children, SqlTypeDescriptor? ResultType)
    : SqlNode(NodeKind.SqlFragment)
{
    internal DeclaredDmlKind? CommandKind { get; init; }
    internal bool HasOuterWhere { get; init; }
    internal bool EndsWithLineComment { get; init; }
    internal string? ConversionId { get; init; }
    internal bool HasResultQueryRole { get; init; }
    public ImmutableArray<string> TextSegments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(TextSegments);
    public ImmutableArray<int> Slots { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Slots);
    public ImmutableArray<SqlNode> Children { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Children);
}

internal sealed record SqlFragmentTableNode(SqlFragmentNode Fragment, RelationId Relation, string Alias, ResultShape Shape)
    : SqlNode(NodeKind.SqlFragmentTable);

internal sealed record SqlFragmentQueryNode(SqlFragmentNode Fragment, RelationId OutputRelation, ResultShape Shape)
    : QueryNode(NodeKind.SqlFragmentQuery);


internal sealed record SqlPartListNode(ImmutableArray<SqlNode> Parts) : SqlNode(NodeKind.SqlPartList)
{
    public ImmutableArray<SqlNode> Parts { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Parts);
}


internal enum DeclaredDmlKind { Insert, Update, Delete }
internal sealed record SqlFragmentCommandNode(SqlFragmentNode Fragment, DeclaredDmlKind Command, bool AllowAllRows)
    : SqlNode(NodeKind.SqlFragmentCommand);
internal sealed record SqlFragmentStorageNode(SqlFragmentNode Fragment) : SqlNode(NodeKind.SqlFragmentStorage);

internal sealed record IdentifierPartNode(SqlName Name) : SqlNode(NodeKind.IdentifierPart);
internal sealed record KeywordPartNode(string Text) : SqlNode(NodeKind.KeywordPart);
