namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Projects a runtime-degree row as one positional nested record.</summary>
    public static Field<DynamicRecord> RowField(RowExpressionN row) =>
        RowAsField(QueryProjection.Create<DynamicRecord>([.. ExtendedRowOperations.Fields(row)], ordinalAliases: true));

    /// <summary>Projects a degree-1 row as one typed positional record.</summary>
    public static Field<Row<T1>>
        RowField<T1>(RowExpression<T1> row) =>
        RowAsField(QueryProjection.Create<Row<T1>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-2 row as one typed positional record.</summary>
    public static Field<Row<T1, T2>>
        RowField<T1, T2>(RowExpression<T1, T2> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-3 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3>>
        RowField<T1, T2, T3>(RowExpression<T1, T2, T3> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-4 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4>>
        RowField<T1, T2, T3, T4>(RowExpression<T1, T2, T3, T4> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-5 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5>>
        RowField<T1, T2, T3, T4, T5>(RowExpression<T1, T2, T3, T4, T5> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-6 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6>>
        RowField<T1, T2, T3, T4, T5, T6>(RowExpression<T1, T2, T3, T4, T5, T6> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-7 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7>>
        RowField<T1, T2, T3, T4, T5, T6, T7>(RowExpression<T1, T2, T3, T4, T5, T6, T7> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-8 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-9 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-10 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-11 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-12 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-13 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-14 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-15 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-16 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-17 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-18 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-19 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-20 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-21 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>>([.. row.Fields], ordinalAliases: true));

    /// <summary>Projects a degree-22 row as one typed positional record.</summary>
    public static Field<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>
        RowField<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> row) =>
        RowAsField(QueryProjection.Create<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>>([.. row.Fields], ordinalAliases: true));
}
