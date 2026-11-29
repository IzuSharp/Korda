namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Selects 1 statically typed field with duplicate elimination.</summary>
    public static Query<T1> SelectDistinct<T1>(
        Field<T1> field1) =>
        Select(field1).Distinct();

    /// <summary>Selects 2 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2>> SelectDistinct<T1, T2>(
        Field<T1> field1, Field<T2> field2) =>
        Select(field1, field2).Distinct();

    /// <summary>Selects 3 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3>> SelectDistinct<T1, T2, T3>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3) =>
        Select(field1, field2, field3).Distinct();

    /// <summary>Selects 4 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4>> SelectDistinct<T1, T2, T3, T4>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4) =>
        Select(field1, field2, field3, field4).Distinct();

    /// <summary>Selects 5 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5>> SelectDistinct<T1, T2, T3, T4, T5>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5) =>
        Select(field1, field2, field3, field4, field5).Distinct();

    /// <summary>Selects 6 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6>> SelectDistinct<T1, T2, T3, T4, T5, T6>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6) =>
        Select(field1, field2, field3, field4, field5, field6).Distinct();

    /// <summary>Selects 7 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7) =>
        Select(field1, field2, field3, field4, field5, field6, field7).Distinct();

    /// <summary>Selects 8 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8).Distinct();

    /// <summary>Selects 9 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9).Distinct();

    /// <summary>Selects 10 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10).Distinct();

    /// <summary>Selects 11 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11).Distinct();

    /// <summary>Selects 12 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12).Distinct();

    /// <summary>Selects 13 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13).Distinct();

    /// <summary>Selects 14 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14).Distinct();

    /// <summary>Selects 15 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15).Distinct();

    /// <summary>Selects 16 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16).Distinct();

    /// <summary>Selects 17 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16,
        field17).Distinct();

    /// <summary>Selects 18 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16,
        field17, field18).Distinct();

    /// <summary>Selects 19 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16,
        field17, field18, field19).Distinct();

    /// <summary>Selects 20 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16,
        field17, field18, field19, field20).Distinct();

    /// <summary>Selects 21 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16,
        field17, field18, field19, field20, field21).Distinct();

    /// <summary>Selects 22 statically typed fields with duplicate elimination.</summary>
    public static Query<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> SelectDistinct<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21, Field<T22> field22) =>
        Select(field1, field2, field3, field4, field5, field6, field7, field8,
        field9, field10, field11, field12, field13, field14, field15, field16,
        field17, field18, field19, field20, field21, field22).Distinct();
}
