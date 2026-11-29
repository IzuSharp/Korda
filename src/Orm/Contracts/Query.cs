namespace Korda.Orm;

/// <summary>A typed immutable query expression.</summary>
public sealed class Query<TRow> : IStatementPart
{
    SqlNode IStatementPart.StatementNode => Node;
    ParameterValues IStatementPart.StatementCaptures => Captured;
    ResultShape? IStatementPart.DeclaredResult => Projection.Shape;

    /// <summary>The fields and shape produced by this operation.</summary>
    public Projection<TRow> Projection { get; }
    internal QueryNode Node { get; }
    internal ParameterValues Captured { get; }
    // AND/OR immediately following an omitted join belong to its discarded qualification.
    internal bool OmittedJoinCondition { get; init; }

    internal Query(Projection<TRow> projection, QueryNode node, ParameterValues captured) =>
        (Projection, Node, Captured) = (projection, node, captured);
}

/// <summary>The direction in which rows are ordered.</summary>
public enum SortDirection
{
    /// <summary>The ascending option.</summary>
    Ascending,
    /// <summary>The descending option.</summary>
    Descending,
    /// <summary>Omit the direction keyword and use the SQL default.</summary>
    Default,
}
/// <summary>The position of NULLs in an ordered result.</summary>
public enum NullOrder
{
    /// <summary>Use the profile default.</summary>
    Unspecified,
    /// <summary>The first option.</summary>
    First,
    /// <summary>The last option.</summary>
    Last,
}
/// <summary>The row matching and correlation policy of a join.</summary>
public enum JoinKind
{
    /// <summary>The inner option.</summary>
    Inner,
    /// <summary>The left option.</summary>
    Left,
    /// <summary>The right option.</summary>
    Right,
    /// <summary>The full option.</summary>
    Full,
    /// <summary>The cross option.</summary>
    Cross,
    /// <summary>The lateral inner option.</summary>
    LateralInner,
    /// <summary>The lateral left option.</summary>
    LateralLeft,
    /// <summary>Return the left row when a right match exists.</summary>
    LeftSemi,
    /// <summary>Return the left row when no right match exists.</summary>
    LeftAnti,
    /// <summary>Match columns with the same name on both sides.</summary>
    NaturalInner,
    /// <summary>Preserve left rows in a join on common column names.</summary>
    NaturalLeft,
    /// <summary>Preserve right rows in a join on common column names.</summary>
    NaturalRight,
    /// <summary>Preserve both inputs in a join on common column names.</summary>
    NaturalFull,
    /// <summary>Require the database to respect the declared join order.</summary>
    Straight,
}
/// <summary>A scalar expression or explicitly directed SQL ordering key.</summary>
public interface IOrderField { }

/// <summary>An order field retaining its declared scalar CLR carrier.</summary>
public interface IOrderField<T> : IOrderField { }

/// <summary>An order key, direction and explicit or default NULL placement.</summary>
public sealed record SortField(IField Field, SortDirection Direction, NullOrder Nulls) : IOrderField
{
    internal bool Omit { get; init; }
}
