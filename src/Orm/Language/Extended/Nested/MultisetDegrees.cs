using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Aggregates all positional rows of degree 1.</summary>
    public static Field<ImmutableArray<Row<T1>>>
        MultisetAgg<T1>(
            Field<T1> f1) =>
        MultisetAgg(QueryProjection.Create<Row<T1>>(
            [f1], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 1.</summary>
    public static Field<ImmutableArray<Row<T1>>>
        MultisetAggDistinct<T1>(
            Field<T1> f1) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1>>(
            [f1], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 2.</summary>
    public static Field<ImmutableArray<Row<T1, T2>>>
        MultisetAgg<T1, T2>(
            Field<T1> f1, Field<T2> f2) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2>>(
            [f1, f2], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 2.</summary>
    public static Field<ImmutableArray<Row<T1, T2>>>
        MultisetAggDistinct<T1, T2>(
            Field<T1> f1, Field<T2> f2) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2>>(
            [f1, f2], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 3.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3>>>
        MultisetAgg<T1, T2, T3>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3>>(
            [f1, f2, f3], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 3.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3>>>
        MultisetAggDistinct<T1, T2, T3>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3>>(
            [f1, f2, f3], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 4.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4>>>
        MultisetAgg<T1, T2, T3, T4>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4>>(
            [f1, f2, f3, f4], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 4.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4>>>
        MultisetAggDistinct<T1, T2, T3, T4>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4>>(
            [f1, f2, f3, f4], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 5.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5>>>
        MultisetAgg<T1, T2, T3, T4, T5>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5>>(
            [f1, f2, f3, f4, f5], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 5.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5>>(
            [f1, f2, f3, f4, f5], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 6.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6>>(
            [f1, f2, f3, f4, f5, f6], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 6.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6>>(
            [f1, f2, f3, f4, f5, f6], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 7.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7>>(
            [f1, f2, f3, f4, f5, f6, f7], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 7.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7>>(
            [f1, f2, f3, f4, f5, f6, f7], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 8.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8>>(
            [f1, f2, f3, f4, f5, f6, f7, f8], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 8.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8>>(
            [f1, f2, f3, f4, f5, f6, f7, f8], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 9.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 9.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 10.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 10.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 11.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 11.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 12.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 12.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 13.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 13.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 14.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 14.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 15.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 15.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 16.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 16.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 17.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 17.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 18.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 18.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 19.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 19.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 20.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19, f20], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 20.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19, f20], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 21.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20, Field<T21> f21) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19, f20, f21], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 21.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20, Field<T21> f21) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19, f20, f21], ordinalAliases: true));

    /// <summary>Aggregates all positional rows of degree 22.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>>
        MultisetAgg<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20, Field<T21> f21,
            Field<T22> f22) =>
        MultisetAgg(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19, f20, f21, f22], ordinalAliases: true));

    /// <summary>Aggregates distinct positional rows of degree 22.</summary>
    public static Field<ImmutableArray<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>>
        MultisetAggDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
            Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8>
            f8, Field<T9> f9, Field<T10> f10, Field<T11> f11, Field<T12> f12, Field<T13> f13, Field<T14> f14, Field<T15>
            f15, Field<T16> f16, Field<T17> f17, Field<T18> f18, Field<T19> f19, Field<T20> f20, Field<T21> f21,
            Field<T22> f22) =>
        MultisetAggDistinct(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>(
            [f1, f2, f3, f4, f5, f6, f7, f8, f9, f10, f11, f12, f13, f14, f15, f16, f17, f18, f19, f20, f21, f22], ordinalAliases: true));

}
