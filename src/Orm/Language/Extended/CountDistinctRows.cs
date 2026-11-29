namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Counts distinct rows of degree 1 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1>(RowExpression<T1> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 1 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1>(RowExpression<T1> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 2 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2>(RowExpression<T1, T2> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 2 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2>(RowExpression<T1, T2> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 3 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3>(RowExpression<T1, T2, T3> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 3 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3>(RowExpression<T1, T2, T3> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 4 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4>(RowExpression<T1, T2, T3, T4> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 4 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4>(RowExpression<T1, T2, T3, T4> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 5 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5>(RowExpression<T1, T2, T3, T4, T5> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 5 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5>(RowExpression<T1, T2, T3, T4, T5> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 6 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6>(RowExpression<T1, T2, T3, T4, T5, T6> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 6 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6>(RowExpression<T1, T2, T3, T4, T5, T6> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 7 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7>(RowExpression<T1, T2, T3, T4, T5, T6, T7> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 7 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7>(RowExpression<T1, T2, T3, T4, T5, T6, T7> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 8 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 8 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 9 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 9 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 10 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 10 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 11 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 11 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 12 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 12 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 13 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 13 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 14 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 14 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 15 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 15 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 16 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 16 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 17 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 17 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 18 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 18 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 19 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 19 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 20 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 20 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 21 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 21 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 22 with SQL component semantics.</summary>
    public static Field<long> CountDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows of degree 22 with SQL component semantics.</summary>
    public static Field<long> CountLargeDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows with an explicitly selected SQL shape.</summary>
    public static Field<long> CountDistinct(RowExpressionN row) =>
        RowCount(row.Node, row.Captured);

    /// <summary>Counts distinct rows with an explicitly selected SQL shape.</summary>
    public static Field<long> CountLargeDistinct(RowExpressionN row) =>
        RowCount(row.Node, row.Captured);

    private static Field<long> RowCount(RowValueNode row, ParameterValues captured) =>
        new(SqlTypes.Int64, SqlSemanticBuilder.AggregateCall(AggregateId.Count, [row], true, null, [],
            SqlTypes.Int64.Descriptor, null), captured);
}
