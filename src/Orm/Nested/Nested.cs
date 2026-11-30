using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Declares typed nested SQL projections without implicit relationship loading.</summary>
public static class Nested
{
    /// <summary>Flattens a required row in the supplied projection order.</summary>
    public static Field<T> Row<T>(Projection<T> projection) => Sql.RowAsField(projection);

    /// <summary>Uses a proven non-null key to distinguish a missing joined row from an all-null payload.</summary>
    public static Field<NestedRow<T>> Optional<T,TKey>(Projection<T> projection, Field<TKey> presenceKey)
    {
        ArgumentNullException.ThrowIfNull(presenceKey);
        return NestedSemanticRecipes.Optional(projection, ((IFieldPayload)presenceKey).ColumnSource as Table, presenceKey);
    }

    /// <summary>Treats a row with only SQL NULL payload values as absent.</summary>
    public static Field<NestedRow<T>> NullOnAllNull<T>(Projection<T> projection) =>
        NestedSemanticRecipes.Optional(projection, null, null);

    /// <summary>Collects rows in the query's explicit sort order, retaining duplicates.</summary>
    public static Field<ImmutableArray<T>> Collect<T>(Query<T> query, NestedOptions? options = null) =>
        Sql.Collect(query, budget: options?.Budget);

    /// <summary>Collects a bag of rows and preserves an explicitly supplied sort order.</summary>
    public static Field<ImmutableArray<T>> Multiset<T>(Query<T> query, NestedOptions? options = null) =>
        Sql.Multiset(query, budget: options?.Budget);
}
