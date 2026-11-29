// Adapted from jOOQ 3.21.10 SelectLimitPercentStep, SelectWithTiesStep and SelectQueryImpl.
namespace Korda.Orm;

/// <summary>Controls how a SELECT or compound query interprets its row limit.</summary>
public static class FetchOperations
{
    /// <summary>Uses a nonnegative Int32 parameter in the row limit.</summary>
    public static Query<T> Limit<T>(this Query<T> query, Param<int> count) => query.Limit(Sql.Value(count));
    /// <summary>Uses a nonnegative Int64 parameter in the row limit.</summary>
    public static Query<T> Limit<T>(this Query<T> query, Param<long> count) => query.Limit(Sql.Value(count));
    /// <summary>Captures an Int64 row limit.</summary>
    public static Query<T> Limit<T>(this Query<T> query, long count) => query.Limit(Sql.Value(count, SqlTypes.Int64));
    /// <summary>Uses a typed Int32 literal or parameter as the row limit.</summary>
    public static Query<T> Limit<T>(this Query<T> query, Field<int> count) => Page(query, count, false);
    /// <summary>Uses a typed Int64 literal or parameter as the row limit.</summary>
    public static Query<T> Limit<T>(this Query<T> query, Field<long> count) => Page(query, count, false);
    /// <summary>Uses a nonnegative Int32 parameter in the row offset.</summary>
    public static Query<T> Offset<T>(this Query<T> query, Param<int> count) => query.Offset(Sql.Value(count));
    /// <summary>Uses a nonnegative Int64 parameter in the row offset.</summary>
    public static Query<T> Offset<T>(this Query<T> query, Param<long> count) => query.Offset(Sql.Value(count));
    /// <summary>Captures an Int64 row offset.</summary>
    public static Query<T> Offset<T>(this Query<T> query, long count) => query.Offset(Sql.Value(count, SqlTypes.Int64));
    /// <summary>Uses a typed Int32 literal or parameter as the row offset.</summary>
    public static Query<T> Offset<T>(this Query<T> query, Field<int> count) => Page(query, count, true);
    /// <summary>Uses a typed Int64 literal or parameter as the row offset.</summary>
    public static Query<T> Offset<T>(this Query<T> query, Field<long> count) => Page(query, count, true);

    private static Query<T> Page<T, TCount>(Query<T> query, Field<TCount> count, bool offset) =>
        QueryOperations.Replace(query, SqlSemanticBuilder.Page(query.Node, count.Node, offset), count.Captured);

    /// <summary>Interprets the row limit as a percentage of the selected rows.</summary>
    public static Query<T> Percent<T>(this Query<T> query) => query.SetLimitPercent(true);

    /// <summary>Includes every row tied with the last fetched row on the full ordering key.</summary>
    public static Query<T> WithTies<T>(this Query<T> query) => query.SetLimitWithTies(true);

    /// <summary>Returns whether the row count is a percentage.</summary>
    public static bool GetLimitPercent<T>(this Query<T> query) =>
        query.Node is SelectNode { LimitPercent: true } or SetNode { LimitPercent: true };

    /// <summary>Returns whether the row limit includes ties.</summary>
    public static bool GetLimitWithTies<T>(this Query<T> query) =>
        query.Node is SelectNode { LimitWithTies: true } or SetNode { LimitWithTies: true };

    /// <summary>Replaces the percentage interpretation on the current query block.</summary>
    public static Query<T> SetLimitPercent<T>(this Query<T> query, bool percent) =>
        Replace(query, percent, query.GetLimitWithTies());

    /// <summary>Replaces the tie policy on the current query block.</summary>
    public static Query<T> SetLimitWithTies<T>(this Query<T> query, bool ties) =>
        Replace(query, query.GetLimitPercent(), ties);

    private static Query<T> Replace<T>(Query<T> query, bool percent, bool ties)
    {
        var node = SqlSemanticBuilder.Fetch(query.Node, percent, ties);
        return QueryOperations.Replace(query, node);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static QueryNode Fetch(QueryNode query, bool percent, bool ties)
    {
        var (limit, order) = query switch
        {
            SelectNode s => (s.Limit, s.OrderBy),
            SetNode s => (s.Limit, s.OrderBy),
            _ => throw new KordaOrmException("KORM-QUERY-001", "Fetch", "FETCH requires a SELECT or a compound query.")
        };
        if ((percent || ties) && limit is null || ties && order.IsEmpty)
            throw new KordaOrmException("KORM-QUERY-002", "Fetch", "FETCH needs a row limit and WITH TIES needs an explicit ordering.");
        if (percent && limit is ParameterNode { Type.Id.Value: not "int32" })
            throw new KordaOrmException("KORM-QUERY-002", "Fetch", "A parameterized percentage requires Int32.");
        if (percent && limit is LiteralNode { Value: TypedLiteral.IntegerValue { Value: < 0 or > 100 } })
            throw new KordaOrmException("KORM-QUERY-002", "Fetch", "The percentage must be between zero and one hundred.");
        return query switch
        {
            SelectNode s => s with { LimitPercent = percent, LimitWithTies = ties },
            SetNode s => s with { LimitPercent = percent, LimitWithTies = ties },
            _ => throw new InvalidOperationException()
        };
    }
}
