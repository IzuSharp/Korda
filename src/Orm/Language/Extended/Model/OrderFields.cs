// Adapted from jOOQ 3.21.10 SelectOrderByStep, SelectQueryImpl and OrderField.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Accepts scalar fields, sort terms, and one-based output positions as query ordering keys.</summary>
public static partial class OrderFields
{
    /// <summary>Produces an order key that retains the field's CLR carrier in fixed-degree overloads.</summary>
    public static DirectedOrder<T> Order<T>(this Field<T> field, SortDirection direction, NullOrder nulls = NullOrder.Unspecified) =>
        new(field, direction, nulls);

    /// <summary>Clears the output ordering.</summary>
    public static Query<T> OrderBy<T>(this Query<T> query) => query.WithOrderBy([]);

    /// <summary>Orders by mixed scalar fields and explicitly directed sort terms.</summary>
    public static Query<T> OrderBy<T>(this Query<T> query, params IOrderField[] fields) =>
        query.WithOrderBy(fields.Select(Term));

    /// <summary>Orders by an enumerable of mixed scalar fields and sort terms.</summary>
    public static Query<T> OrderBy<T>(this Query<T> query, IEnumerable<IOrderField> fields) =>
        query.WithOrderBy(fields.Select(Term));

    /// <summary>Appends mixed scalar fields and sort terms.</summary>
    public static Query<T> AddOrderBy<T>(this Query<T> query, params IOrderField[] fields) =>
        query.AddOrderBy(fields.Select(Term));

    /// <summary>Appends an enumerable of mixed scalar fields and sort terms.</summary>
    public static Query<T> AddOrderBy<T>(this Query<T> query, IEnumerable<IOrderField> fields) =>
        query.AddOrderBy(fields.Select(Term));

    /// <summary>Preserves the current ordering when no keys are supplied.</summary>
    public static Query<T> AddOrderBy<T>(this Query<T> query) => query;

    /// <summary>Orders by one-based positions in the current output projection.</summary>
    public static Query<T> OrderBy<T>(this Query<T> query, params int[] positions) =>
        query.WithOrderBy(Positions(query, positions));

    /// <summary>Appends one-based positions in the current output projection.</summary>
    public static Query<T> AddOrderBy<T>(this Query<T> query, params int[] positions) =>
        query.AddOrderBy(Positions(query, positions));

    private static IEnumerable<SortField> Positions<T>(Query<T> query, int[] positions)
    {
        ArgumentNullException.ThrowIfNull(positions);
        int degree = query.Projection.Fields.Length;
        return positions.Select(p => p >= 1 && p <= degree
            ? Sql.Literal(p).SortDefault()
            : throw Diagnostics.Range("KORM-QUERY-002", nameof(positions), "An ORDER BY position must identify a visible output."));
    }

    private static SortField Term(IOrderField key) => key switch
    {
        SortField sort => sort,
        IDirectedOrder directed => directed.Term,
        IField field => new(field, SortDirection.Default, NullOrder.Unspecified),
        _ => throw Diagnostics.Argument("KORM-QUERY-002", nameof(key), "An order key must be a typed field or a sort term.")
    };
}

internal static partial class SqlSemanticBuilder
{
    // Only a query-level ORDER BY interprets a bare integer as a select-list position.
    // Resolve that reference before moving the key into a predicate or window.
    internal static ProjectionItem? OrderPosition(SqlNode key, ImmutableArray<ProjectionItem> projection)
    {
        if (key is not LiteralNode { Value: TypedLiteral.IntegerValue position }) return null;
        if (position.Value < 1 || position.Value > projection.Length)
            throw new KordaOrmException("KORM-QUERY-002", "OrderBy", "The order key refers to an out-of-range projection position.");
        return projection[(int)position.Value - 1];
    }

    internal static SelectNode ResolvePositions(SelectNode select)
    {
        if (!select.OrderBy.Any(key => key.Expression is LiteralNode { Value: TypedLiteral.IntegerValue })) return select;
        return select with { OrderBy = [.. select.OrderBy.Select(key => OrderPosition(key.Expression, select.Projection) is { } output
            ? key with { Expression = output.Expression, Type = output.Type } : key)] };
    }
}

internal interface IDirectedOrder { SortField Term { get; } }

/// <summary>A directed order expression retaining the scalar carrier of its original field.</summary>
public sealed class DirectedOrder<T> : IOrderField<T>, IDirectedOrder
{
    /// <summary>The closed field to which this ordering applies.</summary>
    public Field<T> Field { get; }
    /// <summary>The immutable direction and NULL ordering.</summary>
    public SortField Term { get; }
    internal DirectedOrder(Field<T> field, SortDirection direction, NullOrder nulls)
    {
        Field = field;
        Term = field.Sort(direction).WithNullOrdering(nulls);
    }
}
