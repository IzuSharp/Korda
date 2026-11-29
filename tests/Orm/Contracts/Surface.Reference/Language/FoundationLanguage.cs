namespace Korda.Orm;

public static partial class QueryOperations
{
    public static Query<T> CrossJoin<T>(this Query<T> query, TableLike table) => throw null!;
    public static Query<T> DistinctOn<T>(this Query<T> query, params IField[] keys) => throw null!;
    public static Query<T> Qualify<T>(this Query<T> query, Condition predicate) => throw null!;
    public static Query<T> IntersectAll<T>(this Query<T> query, Query<T> other) => throw null!;
    public static Query<T> ExceptAll<T>(this Query<T> query, Query<T> other) => throw null!;
    public static Query<T> ForUpdate<T>(this Query<T> query, params TableLike[] of) => throw null!;
    public static Query<T> ForShare<T>(this Query<T> query, params TableLike[] of) => throw null!;
    public static Query<T> NoWait<T>(this Query<T> query) => throw null!;
    public static Query<T> SkipLocked<T>(this Query<T> query) => throw null!;
}

public static partial class Sql
{
    public static Cte<T> Cte<T>(string name, Query<T> query) => throw null!;
    public static Cte<T> RecursiveCte<T>(string name, ResultShape columns,
        Func<CteReference<T>, Query<T>> build) => throw null!;
    public static Condition Exists<T>(Query<T> query) => throw null!;
    public static Field<T?> Scalar<T>(Query<T> query) where T : struct => throw null!;
    public static Field<T?> Scalar<T>(Query<T?> query) where T : struct => throw null!;
    public static Field<T?> ScalarReference<T>(Query<T> query) where T : class => throw null!;
    public static WindowSpec Window() => throw null!;
    public static Field<long> RowNumber() => throw null!;
    public static Field<long> Rank() => throw null!;
    public static Field<long> DenseRank() => throw null!;
}

public static partial class RelationalOperations
{
    public static Query<T> With<T>(this Query<T> query, params Cte[] definitions) => throw null!;
    public static CteReference<T> As<T>(this Cte<T> cte, string alias) => throw null!;
    public static Cte<T> Materialize<T>(this Cte<T> cte, CteMaterialization materialization) => throw null!;
    public static DerivedTable<T> AsTable<T>(this Query<T> query, string alias) => throw null!;
    public static WindowSpec PartitionBy(this WindowSpec window, params IField[] fields) => throw null!;
    public static WindowSpec OrderBy(this WindowSpec window, params SortField[] fields) => throw null!;
    public static WindowSpec RowsBetween(this WindowSpec window, WindowBound start, WindowBound end) => throw null!;
    public static WindowSpec RangeBetween(this WindowSpec window, WindowBound start, WindowBound end) => throw null!;
    public static WindowSpec GroupsBetween(this WindowSpec window, WindowBound start, WindowBound end) => throw null!;
    public static WindowSpec Exclude(this WindowSpec window, WindowExclusion exclusion) => throw null!;
    public static NamedWindow As(this WindowSpec window, string name) => throw null!;
    public static Query<T> Window<T>(this Query<T> query, NamedWindow window) => throw null!;
    public static Field<T> Over<T>(this Field<T> function, WindowSpec window) => throw null!;
    public static Field<T> Over<T>(this Field<T> function, NamedWindow window) => throw null!;
}

public static partial class ExtendedRelationalOperations
{
    public static Query<T> ForNoKeyUpdate<T>(this Query<T> query, params TableLike[] of) => throw null!;
    public static Query<T> ForKeyShare<T>(this Query<T> query, params TableLike[] of) => throw null!;
    public static Query<T> WaitFor<T>(this Query<T> query, int seconds) => throw null!;
    public static Query<T> ForUpdateOfFields<T>(this Query<T> query, params IField[] fields) => throw null!;
    public static Query<T> ForShareOfFields<T>(this Query<T> query, params IField[] fields) => throw null!;
    public static Query<T> ForNoKeyUpdateOfFields<T>(this Query<T> query, params IField[] fields) => throw null!;
    public static Query<T> ForKeyShareOfFields<T>(this Query<T> query, params IField[] fields) => throw null!;
}
