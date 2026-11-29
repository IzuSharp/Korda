using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class FieldOperations
{
    public static Field<T> As<T>(this Field<T> field, string alias) => throw null!;
    public static Condition Eq<T>(this Field<T> field, T value) => throw null!;
    public static Condition Eq<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition Eq<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition Ne<T>(this Field<T> field, T value) => throw null!;
    public static Condition Ne<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition Ne<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition Lt<T>(this Field<T> field, T value) => throw null!;
    public static Condition Lt<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition Lt<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition Le<T>(this Field<T> field, T value) => throw null!;
    public static Condition Le<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition Le<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition Gt<T>(this Field<T> field, T value) => throw null!;
    public static Condition Gt<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition Gt<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition Ge<T>(this Field<T> field, T value) => throw null!;
    public static Condition Ge<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition Ge<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition IsDistinctFrom<T>(this Field<T> field, T value) => throw null!;
    public static Condition IsDistinctFrom<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition IsDistinctFrom<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition IsNotDistinctFrom<T>(this Field<T> field, T value) => throw null!;
    public static Condition IsNotDistinctFrom<T>(this Field<T> field, Param<T> value) => throw null!;
    public static Condition IsNotDistinctFrom<T>(this Field<T> field, Field<T> value) => throw null!;
    public static Condition IsNull<T>(this Field<T> field) => throw null!;
    public static Condition IsNotNull<T>(this Field<T> field) => throw null!;
    public static Condition In<T>(this Field<T> field, ListParam<T> values) => throw null!;
    public static Condition In<T>(this Field<T> field, IEnumerable<T> values) => throw null!;
    public static Condition In<T>(this Field<T> field, Query<T> values) => throw null!;
    public static Condition NotIn<T>(this Field<T> field, ListParam<T> values) => throw null!;
    public static Condition NotIn<T>(this Field<T> field, IEnumerable<T> values) => throw null!;
    public static Condition NotIn<T>(this Field<T> field, Query<T> values) => throw null!;
    public static SortField Asc<T>(this Field<T> field, NullOrder nulls = NullOrder.Unspecified) => throw null!;
    public static SortField Desc<T>(this Field<T> field, NullOrder nulls = NullOrder.Unspecified) => throw null!;
}

public static partial class ConditionOperations
{
    public static Condition And(this Condition left, Condition right) => throw null!;
    public static Condition Or(this Condition left, Condition right) => throw null!;
    public static Condition Not(this Condition value) => throw null!;
}

public static partial class QueryOperations
{
    public static Query<TRow> From<TRow>(this Query<TRow> query, TableLike table) => throw null!;
    public static Query<TRow> Where<TRow>(this Query<TRow> query, Condition condition) => throw null!;
    public static Query<TRow> Join<TRow>(this Query<TRow> query, TableLike table, Condition on, JoinKind kind = JoinKind.Inner) => throw null!;
    public static Query<TRow> GroupBy<TRow>(this Query<TRow> query, params IField[] fields) => throw null!;
    public static Query<TRow> Having<TRow>(this Query<TRow> query, Condition condition) => throw null!;
    public static Query<TRow> OrderBy<TRow>(this Query<TRow> query, params SortField[] fields) => throw null!;
    public static Query<TRow> Distinct<TRow>(this Query<TRow> query) => throw null!;
    public static Query<TRow> Limit<TRow>(this Query<TRow> query, int count) => throw null!;
    public static Query<TRow> LimitLiteral<TRow>(this Query<TRow> query, int count) => throw null!;
    public static Query<TRow> Offset<TRow>(this Query<TRow> query, int count) => throw null!;
    public static Query<TRow> Union<TRow>(this Query<TRow> query, Query<TRow> other) => throw null!;
    public static Query<TRow> UnionAll<TRow>(this Query<TRow> query, Query<TRow> other) => throw null!;
    public static Query<TRow> Intersect<TRow>(this Query<TRow> query, Query<TRow> other) => throw null!;
    public static Query<TRow> Except<TRow>(this Query<TRow> query, Query<TRow> other) => throw null!;
}

public static partial class Sql
{
    public static Param<T> Param<T>(string name, SqlType<T> type) => throw null!;
    public static ListParam<T> ListParam<T>(string name, SqlType<T> elementType) => throw null!;
    public static Field<T> Literal<T>(T value, SqlType<T> type) => throw null!;
    public static Projection<T> Project<T>(params IField[] fields) => throw null!;
    public static Query<T> Select<T>(Projection<T> projection) => throw null!;
    public static Query<T> Select<T>(Field<T> field) => throw null!;
    public static Query<Row<T1, T2>> Select<T1, T2>(Field<T1> first, Field<T2> second) => throw null!;
    public static Query<DynamicRecord> SelectDynamic(params IField[] fields) => throw null!;
    public static Condition True() => throw null!;
    public static Condition False() => throw null!;
    public static Condition Unknown() => throw null!;
}
