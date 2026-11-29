using System.Collections.Immutable;

namespace Korda.Orm;

internal sealed record CteDefinitionNode(CteId Id, string Name,
    ResultShape Columns, SqlNode Body, bool Recursive,
    CteMaterialization Materialization) : SqlNode(NodeKind.CteDefinition)
{
    internal bool HasDeclaredColumnNames { get; init; }
    internal bool ExplicitRecursiveKeyword { get; init; }
    internal bool UsesRecursiveKeyword => Recursive || ExplicitRecursiveKeyword;
}
internal sealed record CteReferenceNode(CteId Cte, RelationId Relation,
    string Alias) : SqlNode(NodeKind.CteReference)
{
    internal ResultShape? Columns { get; init; }
}
internal sealed record DerivedTableNode(QueryNode Query, RelationId Relation,
    string Alias) : SqlNode(NodeKind.DerivedTable)
{
    internal bool IsTableAlias { get; init; }
    internal ResultShape? Columns { get; init; }
}
internal sealed record WindowFrameNode(WindowFrameUnit Unit, WindowBound Start,
    WindowBound End, WindowExclusion? Exclusion);
internal sealed record WindowNode(ImmutableArray<SqlNode> Partition,
    ImmutableArray<SortNode> Order, WindowFrameNode? Frame, string? BaseWindowName = null)
    : SqlNode(NodeKind.Window)
{
    public ImmutableArray<SqlNode> Partition { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Partition);
    public ImmutableArray<SortNode> Order { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Order);
}
internal sealed record NamedWindowNode(string Name, WindowNode Definition)
    : SqlNode(NodeKind.NamedWindow);
internal sealed record OverNode(SqlNode Function, WindowNode? InlineWindow,
    string? WindowName, SqlTypeDescriptor ResultType, string? ConversionId)
    : SqlNode(NodeKind.Over)
{
    internal NamedWindowNode? DeclaredWindow { get; init; }
}
internal sealed record ExistsNode(QueryNode Query) : SqlNode(NodeKind.Exists);
internal sealed record ScalarSubqueryNode(QueryNode Query,
    SqlTypeDescriptor ResultType, string? ConversionId)
    : SqlNode(NodeKind.ScalarSubquery);

internal sealed record SelectNullTestNode(QueryNode Query, ImmutableArray<string> Columns, bool Negated) : SqlNode(NodeKind.SelectNullTest)
{
    public ImmutableArray<string> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
}
