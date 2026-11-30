namespace Korda.Orm;

/// <summary>Explicit duplicate-removing forms of the SQL set operators.</summary>
public static class CompoundOperations
{
    /// <summary>Returns distinct rows from both operands.</summary>
    public static Query<T> UnionDistinct<T>(this Query<T> query, Query<T> other) => query.Union(other);

    /// <summary>Returns distinct rows that occur in both operands.</summary>
    public static Query<T> IntersectDistinct<T>(this Query<T> query, Query<T> other) => query.Intersect(other);

    /// <summary>Returns distinct left rows that do not occur on the right.</summary>
    public static Query<T> ExceptDistinct<T>(this Query<T> query, Query<T> other) => query.Except(other);
}
