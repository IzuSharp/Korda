namespace Korda.Orm;

/// <summary>A pending ordered-set MODE. Its order field determines the result carrier.</summary>
public sealed class OrderedAggregateFunctionOfDeferredType
{
    internal static OrderedAggregateFunctionOfDeferredType Instance { get; } = new();
    private OrderedAggregateFunctionOfDeferredType() { }

    /// <summary>Completes MODE using a value field's SQL type and explicit sort policy.</summary>
    public Field<T?> WithinGroupOrderBy<T>(Field<T> field, SortDirection direction = SortDirection.Ascending,
        NullOrder nulls = NullOrder.Unspecified) where T : struct => Ordered(Sql.Mode(field), field, direction, nulls);

    /// <summary>Completes MODE over an already nullable input.</summary>
    public Field<T?> WithinGroupOrderBy<T>(Field<T?> field, SortDirection direction = SortDirection.Ascending,
        NullOrder nulls = NullOrder.Unspecified) where T : struct => Ordered(Sql.Mode(field), field, direction, nulls);

    /// <summary>Completes MODE over a reference input whose SQL NULL state is declared by the field.</summary>
    public Field<T?> WithinGroupOrderByReference<T>(Field<T> field, SortDirection direction = SortDirection.Ascending,
        NullOrder nulls = NullOrder.Unspecified) where T : class? => Ordered(Sql.ModeReference(field), field, direction, nulls);

    internal static Field<T> Ordered<T>(Field<T> result, IField field, SortDirection direction, NullOrder nulls) =>
        result.WithinGroupOrderBy(new SortField(field, direction, nulls));
}

public static partial class Sql
{
    /// <summary>Begins the ordered-set MODE aggregate. Supply its typed order field to complete it.</summary>
    public static OrderedAggregateFunctionOfDeferredType Mode() => OrderedAggregateFunctionOfDeferredType.Instance;
}
