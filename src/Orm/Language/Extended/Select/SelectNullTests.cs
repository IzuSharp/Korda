namespace Korda.Orm;

/// <summary>Tests a query's complete scalar or row-valued result for SQL nullness.</summary>
public static class SelectNullTests
{
    /// <summary>Tests the scalar result for NULL or counts exactly one row whose columns are all NULL.</summary>
    public static Condition IsNull<T>(this Query<T> query) => Test(query, false);

    /// <summary>Tests the scalar result for non-NULL or counts exactly one row whose columns are all non-NULL.</summary>
    public static Condition IsNotNull<T>(this Query<T> query) => Test(query, true);

    private static Condition Test<T>(Query<T> query, bool negated)
    {
        ArgumentNullException.ThrowIfNull(query);
        SqlSemanticBuilder.RequireFlat(query.Projection.Shape, query.Projection.Shape.Columns.Length);
        return new(new SelectNullTestNode(query.Node, [.. query.Projection.Shape.Columns.Select(c => c.Alias)], negated), query.Captured);
    }
}
