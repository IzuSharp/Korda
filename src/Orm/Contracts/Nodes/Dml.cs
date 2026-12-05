using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>How INSERT identifies a unique constraint for conflict handling.</summary>
public enum ConflictTargetKind
{
    /// <summary>The columns option.</summary>
    Columns,
    /// <summary>The constraint option.</summary>
    Constraint,
    /// <summary>Allow any applicable unique key to select a conflict.</summary>
    AnyUniqueKey,
}
/// <summary>The conflict resolution action of an INSERT.</summary>
public enum ConflictAction
{
    /// <summary>The do nothing option.</summary>
    DoNothing,
    /// <summary>The do update option.</summary>
    DoUpdate,
}
internal abstract record UpdateAssignment(SqlNode Value);
internal sealed record AssignmentNode(ColumnNode Target, SqlNode Value) : UpdateAssignment(Value)
{
    // The physical name comparison is decided when a rendering profile is known.
    internal ImmutableArray<string> OmittedKeys { get; init; } = [];
    internal AssignmentNode? Previous { get; init; }
}
internal sealed record RowAssignmentNode(RowValueNode Target, SqlNode Value) : UpdateAssignment(Value);
internal sealed record ConflictTargetNode(ConflictTargetKind Kind,
    ImmutableArray<ColumnNode> Columns, SqlName? Constraint, SqlNode? Predicate)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<ColumnNode> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
}
internal sealed record ConflictNode(ConflictTargetNode Target, ConflictAction Action,
    ImmutableArray<AssignmentNode> Assignments, SqlNode? UpdateWhere)
{
    public ImmutableArray<AssignmentNode> Assignments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Assignments);
}
internal abstract record InsertSource;
internal sealed record ValuesSource(ImmutableArray<ImmutableArray<SqlNode>> Rows)
    : InsertSource
{
    public ImmutableArray<ImmutableArray<SqlNode>> Rows { get; init => field = Frozen.CopyRows(value); } = Frozen.CopyRows(Rows);
}
internal sealed record QuerySource(QueryNode Query) : InsertSource;
internal sealed record DefaultValuesSource : InsertSource;
internal sealed record InsertNode(TableNode Target, ImmutableArray<ColumnNode> Columns,
    InsertSource? Source, ConflictNode? Conflict, ReturningProjectionNode? Returning,
    ImmutableArray<CteDefinitionNode> Ctes) : DmlNode(NodeKind.Insert)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<ColumnNode> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Ctes);
}
internal sealed record UpdateNode(TableNode Target,
    ImmutableArray<UpdateAssignment> Assignments, ImmutableArray<SqlNode> From,
    SqlNode? Where, bool AllowAllRows, ReturningProjectionNode? Returning,
    ImmutableArray<CteDefinitionNode> Ctes) : DmlNode(NodeKind.Update)
{
    internal ImmutableArray<SortNode> OrderBy { get; init => field = Frozen.Copy(value); } = [];
    internal SqlNode? Limit { get; init; }
    public ImmutableArray<UpdateAssignment> Assignments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Assignments);
    public ImmutableArray<SqlNode> From { get; init => field = Frozen.Copy(value); } = Frozen.Copy(From);
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Ctes);
}
internal sealed record DeleteNode(TableNode Target, ImmutableArray<SqlNode> Using,
    SqlNode? Where, bool AllowAllRows, ReturningProjectionNode? Returning,
    ImmutableArray<CteDefinitionNode> Ctes) : DmlNode(NodeKind.Delete)
{
    internal ImmutableArray<SortNode> OrderBy { get; init => field = Frozen.Copy(value); } = [];
    internal SqlNode? Limit { get; init; }
    public ImmutableArray<SqlNode> Using { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Using);
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Ctes);
}
internal sealed record ExcludedNode(RelationId Target, SqlName Column,
    SqlTypeDescriptor Type) : SqlNode(NodeKind.Excluded)
{
    internal string? ColumnConversionId { get; init; }
    // Dialect-rendering copy only. The semantic node retains the original target identity.
    internal string? InputAlias { get; init; }
}
internal sealed record ProjectionItem(SqlNode Expression, string Alias,
    SqlTypeDescriptor Type);
/// <summary>The requested image of each row affected by a data change.</summary>
public enum DataChangeImage
{
    /// <summary>The row before DELETE or UPDATE.</summary>
    Old,
    /// <summary>The row produced by INSERT or UPDATE.</summary>
    New,
    /// <summary>The final row after trigger effects have completed.</summary>
    Final
}
internal sealed record DataChangeDeltaNode(CteId Change, RelationId Relation, string Alias, DataChangeImage Image,
    DmlNode Mutation, ResultShape Shape) : SqlNode(NodeKind.DataChangeDelta);

internal sealed record ReturningProjectionNode(RelationId Target,
    ImmutableArray<ProjectionItem> Items) : SqlNode(NodeKind.ReturningProjection)
{
    internal DataChangeImage? Image { get; init; }
    internal string? ImageAlias { get; init; }
    internal string? MergeActionAlias { get; init; }
    // Logical members and physical ordinals after nested projection lowering.
    internal ResultShape? NestedResult { get; init; }
    public ImmutableArray<ProjectionItem> Items { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Items);
}

internal enum MergeMatchKind { Matched, NotMatchedByTarget, NotMatchedBySource }
internal enum MergeActionKind { Update, Delete, Insert, DoNothing }
internal enum OverridingIdentity { Default, UserValue, SystemValue }
internal abstract record MergeAction(MergeActionKind Kind);
internal sealed record MergeUpdate(ImmutableArray<AssignmentNode> Assignments) : MergeAction(MergeActionKind.Update)
{
    public ImmutableArray<AssignmentNode> Assignments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Assignments);
}
internal sealed record MergeInsert(ImmutableArray<ColumnNode> Columns, ImmutableArray<SqlNode> Values,
    bool DefaultValues, OverridingIdentity Override) : MergeAction(MergeActionKind.Insert)
{
    /// <summary>The ordered columns of this declaration.</summary>
    public ImmutableArray<ColumnNode> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
    public ImmutableArray<SqlNode> Values { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Values);
}
internal sealed record MergeDelete() : MergeAction(MergeActionKind.Delete);
internal sealed record MergeDoNothing() : MergeAction(MergeActionKind.DoNothing);
internal sealed record MergeClause(MergeMatchKind Match, SqlNode? Condition, MergeAction Action);
internal sealed record MergeNode(ImmutableArray<CteDefinitionNode> Ctes, TableNode Target,
    SqlNode Source, SqlNode On, ImmutableArray<MergeClause> Clauses,
    ReturningProjectionNode? Returning) : DmlNode(NodeKind.Merge)
{
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Ctes);
    public ImmutableArray<MergeClause> Clauses { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Clauses);
}

// The deprecated keyed input is distinct from the SQL-standard ordered-clause MERGE.
// The supplied key list may be empty when the selected profile resolves the primary key.
internal sealed record KeyedMergeNode(TableNode Target, ImmutableArray<ColumnNode> Columns,
    ImmutableArray<ColumnNode> Keys, InsertSource Source) : DmlNode(NodeKind.KeyedMerge)
{
    public ImmutableArray<CteDefinitionNode> Ctes { get; init => field = Frozen.Copy(value); } = [];
    public ImmutableArray<ColumnNode> Columns { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Columns);
    public ImmutableArray<ColumnNode> Keys { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Keys);
    public InsertSource Source { get; init => field = CheckSource(value); } = CheckSource(Source);

    private static InsertSource CheckSource(InsertSource source) => source switch
    {
        ValuesSource { Rows: [{ IsEmpty: false }] } or QuerySource => source,
        _ => throw new KordaOrmException("KORM-QUERY-002", "KeyedMerge", "Expected one nonempty value row or a source query.")
    };
}
