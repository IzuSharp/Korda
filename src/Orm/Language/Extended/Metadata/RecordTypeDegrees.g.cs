namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Declares a typed record of degree 1 in field order.</summary>
    public static SqlRecordType<Row<T1>> RecordType<T1>(
        Field<T1> field1) =>
        new([field1]);

    /// <summary>Declares a typed record of degree 2 in field order.</summary>
    public static SqlRecordType<Row<T1, T2>> RecordType<T1, T2>(
        Field<T1> field1, Field<T2> field2) =>
        new([field1, field2]);

    /// <summary>Declares a typed record of degree 3 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3>> RecordType<T1, T2, T3>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3) =>
        new([field1, field2, field3]);

    /// <summary>Declares a typed record of degree 4 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4>> RecordType<T1, T2, T3, T4>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4) =>
        new([field1, field2, field3, field4]);

    /// <summary>Declares a typed record of degree 5 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5>> RecordType<T1, T2, T3, T4, T5>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5) =>
        new([field1, field2, field3, field4, field5]);

    /// <summary>Declares a typed record of degree 6 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6>> RecordType<T1, T2, T3, T4, T5, T6>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6) =>
        new([field1, field2, field3, field4, field5, field6]);

    /// <summary>Declares a typed record of degree 7 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7>> RecordType<T1, T2, T3, T4, T5, T6, T7>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7) =>
        new([field1, field2, field3, field4, field5, field6, field7]);

    /// <summary>Declares a typed record of degree 8 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8]);

    /// <summary>Declares a typed record of degree 9 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9]);

    /// <summary>Declares a typed record of degree 10 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10]);

    /// <summary>Declares a typed record of degree 11 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11]);

    /// <summary>Declares a typed record of degree 12 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12]);

    /// <summary>Declares a typed record of degree 13 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13]);

    /// <summary>Declares a typed record of degree 14 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14]);

    /// <summary>Declares a typed record of degree 15 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15]);

    /// <summary>Declares a typed record of degree 16 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16]);

    /// <summary>Declares a typed record of degree 17 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17]);

    /// <summary>Declares a typed record of degree 18 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17, field18]);

    /// <summary>Declares a typed record of degree 19 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17, field18, field19]);

    /// <summary>Declares a typed record of degree 20 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17, field18, field19, field20]);

    /// <summary>Declares a typed record of degree 21 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17, field18, field19, field20, field21]);

    /// <summary>Declares a typed record of degree 22 in field order.</summary>
    public static SqlRecordType<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> RecordType<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        Field<T1> field1, Field<T2> field2, Field<T3> field3, Field<T4> field4,
        Field<T5> field5, Field<T6> field6, Field<T7> field7, Field<T8> field8,
        Field<T9> field9, Field<T10> field10, Field<T11> field11, Field<T12> field12,
        Field<T13> field13, Field<T14> field14, Field<T15> field15, Field<T16> field16,
        Field<T17> field17, Field<T18> field18, Field<T19> field19, Field<T20> field20,
        Field<T21> field21, Field<T22> field22) =>
        new([field1, field2, field3, field4, field5, field6, field7, field8, field9, field10, field11, field12, field13, field14, field15, field16, field17, field18, field19, field20, field21, field22]);
}
