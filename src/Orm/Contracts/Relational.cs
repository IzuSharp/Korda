namespace Korda.Orm;

/// <summary>A common table expression definition.</summary>
public abstract class Cte
{
    internal CteDefinitionNode Node { get; }
    internal ParameterValues Captured { get; }
    internal Cte(CteDefinitionNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}

/// <summary>A common table expression with a fixed row type.</summary>
public sealed class Cte<T> : Cte
{
    internal Projection<T> Projection { get; }
    internal Projection<T> BodyProjection { get; }
    internal Cte(CteDefinitionNode node, Projection<T> projection, ParameterValues captured, Projection<T>? bodyProjection = null)
        : base(node, captured) => (Projection, BodyProjection) = (projection, bodyProjection ?? projection);
}

internal interface ICteReferenceShape { ResultShape DeclaredShape { get; } }

/// <summary>A named reference to a common table expression in the enclosing query.</summary>
public sealed class CteReference<T> : TableLike, ICteReferenceShape
{
    ResultShape ICteReferenceShape.DeclaredShape => Shape;
    internal new CteReferenceNode Node => (CteReferenceNode)base.Node;
    internal ResultShape Shape { get; }
    internal override ResultShape ProjectedShape => Shape;

    internal CteReference(CteReferenceNode node, ResultShape shape, ParameterValues captured)
        : base(node.Relation, node with { Columns = shape }, captured) => Shape = shape;
    /// <summary>Gets a typed column bound to this relation instance.</summary>
    public Field<U> Column<U>(string alias, SqlType<U> type) =>
        ProjectedColumn.Create(this, Node.Alias, Shape, alias, type);
}

/// <summary>An aliased subquery whose columns retain their projected types.</summary>
public sealed class DerivedTable<T> : TableLike
{
    internal new DerivedTableNode Node => (DerivedTableNode)base.Node;
    internal ResultShape Shape { get; }
    internal override ResultShape ProjectedShape => Shape;

    internal DerivedTable(DerivedTableNode node, ResultShape shape, ParameterValues captured)
        : base(node.Relation, node with { Columns = shape }, captured) => Shape = shape;
    /// <summary>Gets a typed column bound to this relation instance.</summary>
    public Field<U> Column<U>(string alias, SqlType<U> type) =>
        ProjectedColumn.Create(this, Node.Alias, Shape, alias, type);
}

internal static class ProjectedColumn
{
    internal static Field<T> Create<T>(TableLike owner, string qualifier, ResultShape shape,
        string alias, SqlType<T> type, DocumentOrdinalitySource? ordinality = null)
    {
        var column = shape.RequireColumn(alias);
        if (column.Type != type.Descriptor)
            throw new KordaOrmException("KORM-QUERY-002", "Column", "Projection type differs from the requested column type.");
        return new(type, new ColumnNode(owner.Id, new SqlName([alias]), column.Type, column.ConversionId) { DocumentOrdinality = ordinality },
            owner.Captured, null, owner, new SqlName([qualifier]));
    }
}

/// <summary>The requested materialization policy of a common table expression.</summary>
public enum CteMaterialization
{
    /// <summary>Use the database default.</summary>
    Default,
    /// <summary>The materialized option.</summary>
    Materialized,
    /// <summary>The not materialized option.</summary>
    NotMaterialized,
}
/// <summary>The unit in which a window frame is measured.</summary>
public enum WindowFrameUnit
{
    /// <summary>The rows option.</summary>
    Rows,
    /// <summary>The range option.</summary>
    Range,
    /// <summary>The groups option.</summary>
    Groups,
}
/// <summary>The direction and extent of a window frame boundary.</summary>
public enum WindowBoundKind
{
    /// <summary>The unbounded preceding option.</summary>
    UnboundedPreceding,
    /// <summary>The preceding option.</summary>
    Preceding,
    /// <summary>The current row option.</summary>
    CurrentRow,
    /// <summary>The following option.</summary>
    Following,
    /// <summary>The unbounded following option.</summary>
    UnboundedFollowing,
}
/// <summary>Rows excluded from the current frame.</summary>
public enum WindowExclusion
{
    /// <summary>Exclude no rows.</summary>
    NoOthers,
    /// <summary>The current row option.</summary>
    CurrentRow,
    /// <summary>The group option.</summary>
    Group,
    /// <summary>The ties option.</summary>
    Ties,
}

/// <summary>An immutable SQL window specification.</summary>
public sealed class WindowSpec
{
    internal WindowNode Node { get; }
    internal ParameterValues Captured { get; }
    internal NamedWindow? DeclaredParent { get; }
    internal WindowSpec(WindowNode node, ParameterValues captured, NamedWindow? parent = null) =>
        (Node, Captured, DeclaredParent) = (node, captured, parent);
}

/// <summary>A query-local name and its window definition.</summary>
public sealed class NamedWindow
{
    internal NamedWindowNode Node { get; }
    internal ParameterValues Captured { get; }
    internal WindowSpec Specification { get; }
    internal NamedWindow(NamedWindowNode node, ParameterValues captured, WindowSpec? specification = null) =>
        (Node, Captured, Specification) = (node, captured, specification ?? new WindowSpec(node.Definition, captured));
}

/// <summary>One inclusive boundary of a SQL window frame.</summary>
public sealed class WindowBound
{
    private readonly long offset;

    /// <summary>The direction and extent of the frame boundary.</summary>
    public WindowBoundKind Kind { get; }
    /// <summary>Whether this bound can expose its offset as a fixed integer.</summary>
    public bool IsLiteralOffset => OffsetExpression is null;
    /// <summary>The fixed offset, or an exception when the bound carries an SQL expression.</summary>
    public long Offset => IsLiteralOffset ? offset : throw new InvalidOperationException("The frame offset is an SQL expression.");
    internal SqlNode? OffsetExpression { get; }
    internal ParameterValues Captured { get; }

    internal WindowBound(WindowBoundKind kind, long offset)
    {
        if (offset < 0)
            throw Diagnostics.Argument("KORM-QUERY-004", nameof(offset), "A frame offset must be nonnegative.");
        (Kind, this.offset, Captured) = (kind, offset, ParameterValues.Empty);
    }

    private WindowBound(WindowBoundKind kind, SqlNode expression, ParameterValues captured) =>
        (Kind, OffsetExpression, Captured) = (kind, expression, captured);

    /// <summary>The first position of the partition.</summary>
    public static WindowBound UnboundedPreceding { get; } = new(WindowBoundKind.UnboundedPreceding, 0);
    /// <summary>The current frame position.</summary>
    public static WindowBound CurrentRow { get; } = new(WindowBoundKind.CurrentRow, 0);
    /// <summary>The last position of the partition.</summary>
    public static WindowBound UnboundedFollowing { get; } = new(WindowBoundKind.UnboundedFollowing, 0);
    /// <summary>Creates a frame boundary preceding the current position by the supplied offset.</summary>
    public static WindowBound Preceding(long offset) => new(WindowBoundKind.Preceding, offset);
    /// <summary>Creates a frame boundary following the current position by the supplied offset.</summary>
    public static WindowBound Following(long offset) => new(WindowBoundKind.Following, offset);
    /// <summary>Creates a frame boundary preceding the current position by the supplied offset.</summary>
    public static WindowBound Preceding(Param<long> offset) => FromParam(WindowBoundKind.Preceding, offset);
    /// <summary>Creates a frame boundary following the current position by the supplied offset.</summary>
    public static WindowBound Following(Param<long> offset) => FromParam(WindowBoundKind.Following, offset);
    /// <summary>Creates a frame boundary preceding the current position by the supplied offset.</summary>
    public static WindowBound Preceding(Field<long> offset) => FromField(WindowBoundKind.Preceding, offset);
    /// <summary>Creates a frame boundary following the current position by the supplied offset.</summary>
    public static WindowBound Following(Field<long> offset) => FromField(WindowBoundKind.Following, offset);

    private static WindowBound FromParam(WindowBoundKind kind, Param<long> offset) =>
        FromField(kind, new Field<long>(offset.Type, new ParameterNode(offset.Id, offset.Type.Descriptor), ParameterValues.Empty));

    private static WindowBound FromField(WindowBoundKind kind, Field<long> offset)
    {
        if (offset.TypeDescriptor.Nullability != SqlNullability.NonNull || offset.TypeDescriptor.Id.Value != "int64")
            throw Diagnostics.Argument("KORM-QUERY-004", nameof(offset), "A frame offset must have the nonnullable Int64 SQL type.");
        return new(kind, offset.Node, offset.Captured);
    }
}
