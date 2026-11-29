namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Assigns a degree-1 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1>(
        this UpdateBuilder command, RowExpression<T1> columns,
        RowExpression<T1> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-1 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1>(
        this UpdateBuilder command, RowExpression<T1> columns,
        Query<T1> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-2 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2>(
        this UpdateBuilder command, RowExpression<T1, T2> columns,
        RowExpression<T1, T2> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-2 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2>(
        this UpdateBuilder command, RowExpression<T1, T2> columns,
        Query<Row<T1, T2>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-3 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3>(
        this UpdateBuilder command, RowExpression<T1, T2, T3> columns,
        RowExpression<T1, T2, T3> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-3 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3>(
        this UpdateBuilder command, RowExpression<T1, T2, T3> columns,
        Query<Row<T1, T2, T3>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-4 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4> columns,
        RowExpression<T1, T2, T3, T4> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-4 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4> columns,
        Query<Row<T1, T2, T3, T4>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-5 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5> columns,
        RowExpression<T1, T2, T3, T4, T5> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-5 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5> columns,
        Query<Row<T1, T2, T3, T4, T5>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-6 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6> columns,
        RowExpression<T1, T2, T3, T4, T5, T6> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-6 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6> columns,
        Query<Row<T1, T2, T3, T4, T5, T6>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-7 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-7 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-8 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-8 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-9 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-9 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-10 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-10 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-11 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-11 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-12 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-12 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-13 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-13 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-14 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-14 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-15 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-15 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-16 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-16 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-17 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-17 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-18 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-18 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-19 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-19 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-20 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-20 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-21 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-21 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> query) => SetRowQuery(command, columns.Node, query);

    /// <summary>Assigns a degree-22 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> columns,
        RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> values) => SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns a degree-22 source to the corresponding typed target columns.</summary>
    public static UpdateBuilder Set<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        this UpdateBuilder command, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> columns,
        Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> query) => SetRowQuery(command, columns.Node, query);

}
