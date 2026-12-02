using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Duplicate elimination policy for a SELECT.</summary>
public enum SelectDistinctKind
{
    /// <summary>Preserve all rows.</summary>
    All,
    /// <summary>The distinct option.</summary>
    Distinct,
    /// <summary>Keep one row per DISTINCT ON key.</summary>
    On,
}
/// <summary>The row lock strength requested by a SELECT.</summary>
public enum LockStrength
{
    /// <summary>The update option.</summary>
    Update,
    /// <summary>The share option.</summary>
    Share,
    /// <summary>Lock non-key updates.</summary>
    NoKeyUpdate,
    /// <summary>Request a key-share row lock.</summary>
    KeyShare,
}
/// <summary>How the statement handles rows locked by another transaction.</summary>
public enum LockWait
{
    /// <summary>Use ordinary server waiting.</summary>
    Wait,
    /// <summary>Fail immediately on a locked row.</summary>
    NoWait,
    /// <summary>Skip locked rows.</summary>
    SkipLocked,
    /// <summary>Wait for the specified number of seconds.</summary>
    WaitFor,
}
/// <summary>The SQL set operator joining two query results.</summary>
public enum SetOperationKind
{
    /// <summary>The union option.</summary>
    Union,
    /// <summary>The union all option.</summary>
    UnionAll,
    /// <summary>The intersect option.</summary>
    Intersect,
    /// <summary>The intersect all option.</summary>
    IntersectAll,
    /// <summary>The except option.</summary>
    Except,
    /// <summary>The except all option.</summary>
    ExceptAll,
}

internal enum ViewAccess { Default, CheckOption, ReadOnly }

internal sealed record FixedSelectText(SqlProfile Profile, string Text);
internal sealed record SortNode(SqlNode Expression, SortDirection Direction, NullOrder Nulls)
{
    internal SqlTypeDescriptor? Type { get; init; }
}
internal enum DocumentOrdinalitySource { JsonTable, XmlTable }
internal sealed record ColumnNode(RelationId Relation, SqlName Name,
    SqlTypeDescriptor Type, string? ConversionId = null) : SqlNode(NodeKind.Column)
{
    internal DocumentOrdinalitySource? DocumentOrdinality { get; init; }
}
internal sealed record DistinctSpecNode(SelectDistinctKind Kind, ImmutableArray<SqlNode> Keys)
{
    // DISTINCT ON takes precedence during rendering; clearing its keys restores the independent DISTINCT flag.
    internal bool PlainDistinct { get; init; } = Kind == SelectDistinctKind.Distinct;
    public ImmutableArray<SqlNode> Keys { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Keys);
}
internal sealed record LockClauseNode(LockStrength Strength,
    ImmutableArray<RelationId> Of, LockWait Wait, int? WaitSeconds = null)
{
    public ImmutableArray<RelationId> Of { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Of);
}
internal sealed record SelectNode(
    ImmutableArray<ProjectionItem> Projection,
    SqlNode? From, ImmutableArray<JoinNode> Joins, SqlNode? Where,
    ImmutableArray<SqlNode> GroupBy, SqlNode? Having,
    ImmutableArray<NamedWindowNode> Windows, SqlNode? Qualify,
    ImmutableArray<SortNode> OrderBy, SqlNode? Limit, SqlNode? Offset,
    DistinctSpecNode Distinct, ImmutableArray<CteDefinitionNode> Ctes,
    LockClauseNode? LockClause) : QueryNode(NodeKind.Select)
{
    internal FixedSelectText? Hint { get; init; }
    // Logical members and physical ordinals after nested projection lowering.
    internal ResultShape? NestedResult { get; init; }
    internal ViewAccess ViewAccess { get; init; }
    internal bool LimitPercent { get; init; }
    internal bool LimitWithTies { get; init; }
    internal SeekNode? Seek { get; init; }
    internal bool OmittedFrom { get; init; }
    internal bool GroupByDistinct { get; init; }

    /// <summary>The fields and shape produced by this operation.</summary>
    public ImmutableArray<ProjectionItem> Projection { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Projection);
    public ImmutableArray<JoinNode> Joins { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Joins);
    public ImmutableArray<SqlNode> GroupBy { get; init => field = Frozen.Copy(value); } = Frozen.Copy(GroupBy);
    public ImmutableArray<NamedWindowNode> Windows { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Windows);
    public ImmutableArray<SortNode> OrderBy { get; init => field = Frozen.Copy(value); } = Frozen.Copy(OrderBy);
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Ctes);
}
// The raw degree of an undeclared relation is known only to the database. This query is internal to a table source.
internal sealed record TableProjectionNode(SqlNode Source, SqlNode? Predicate) : QueryNode(NodeKind.TableProjection);

// A parenthesized table expression exports the names of its unaliased constituents.
internal sealed record JoinedRelationNode(SqlNode Left, JoinNode Join) : SqlNode(NodeKind.JoinedRelation)
{
    // Applied to the completed group before it joins a surrounding relation.
    internal SqlNode? Filter { get; init; }
}

internal sealed record JoinNode(JoinKind JoinKind, SqlNode Right, SqlNode? On)
    : SqlNode(NodeKind.Join)
{
    internal JoinHint? Hint { get; init; }
    internal ImmutableArray<SqlNode> LeftPartition { get; init => field = Frozen.Copy(value); } = [];
    internal ImmutableArray<SqlNode> RightPartition { get; init => field = Frozen.Copy(value); } = [];
    // USING and declared key joins carry column mappings instead of an ON expression.
    internal JoinConstraintNode? Constraint { get; init; }
}
internal sealed record SetNode(SetOperationKind Operation, QueryNode Left,
    QueryNode Right, ImmutableArray<SortNode> OrderBy, SqlNode? Limit,
    SqlNode? Offset, ImmutableArray<CteDefinitionNode> Ctes)
    : QueryNode(NodeKind.Set)
{
    internal ViewAccess ViewAccess { get; init; }
    internal bool LimitPercent { get; init; }
    internal bool LimitWithTies { get; init; }
    public ImmutableArray<SortNode> OrderBy { get; init => field = Frozen.Copy(value); } = Frozen.Copy(OrderBy);
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Ctes);
}
