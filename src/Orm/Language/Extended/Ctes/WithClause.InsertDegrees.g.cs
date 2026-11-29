namespace Korda.Orm;

public partial class WithClause
{
    /// <summary>Begins an insert with 1 typed target column.</summary>
    public InsertRows<T1> InsertInto<T1>(
        Table target, Field<T1> column1) =>
        InsertInto(target).Columns(column1);

    /// <summary>Begins an insert with 2 typed target columns.</summary>
    public InsertRows<T1, T2> InsertInto<T1, T2>(
        Table target, Field<T1> column1, Field<T2> column2) =>
        InsertInto(target).Columns(column1, column2);

    /// <summary>Begins an insert with 3 typed target columns.</summary>
    public InsertRows<T1, T2, T3> InsertInto<T1, T2, T3>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        InsertInto(target).Columns(column1, column2, column3);

    /// <summary>Begins an insert with 4 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4> InsertInto<T1, T2, T3, T4>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4) =>
        InsertInto(target).Columns(column1, column2, column3, column4);

    /// <summary>Begins an insert with 5 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5> InsertInto<T1, T2, T3, T4, T5>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5);

    /// <summary>Begins an insert with 6 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6> InsertInto<T1, T2, T3, T4, T5, T6>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6);

    /// <summary>Begins an insert with 7 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7> InsertInto<T1, T2, T3, T4, T5, T6, T7>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7);

    /// <summary>Begins an insert with 8 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8);

    /// <summary>Begins an insert with 9 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9);

    /// <summary>Begins an insert with 10 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10);

    /// <summary>Begins an insert with 11 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11);

    /// <summary>Begins an insert with 12 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12);

    /// <summary>Begins an insert with 13 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13);

    /// <summary>Begins an insert with 14 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14);

    /// <summary>Begins an insert with 15 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15);

    /// <summary>Begins an insert with 16 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16);

    /// <summary>Begins an insert with 17 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17);

    /// <summary>Begins an insert with 18 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18);

    /// <summary>Begins an insert with 19 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19);

    /// <summary>Begins an insert with 20 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
        Field<T20> column20) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19, column20);

    /// <summary>Begins an insert with 21 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
        Field<T20> column20, Field<T21> column21) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19, column20, column21);

    /// <summary>Begins an insert with 22 typed target columns.</summary>
    public InsertRows<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> InsertInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
        Field<T20> column20, Field<T21> column21, Field<T22> column22) =>
        InsertInto(target).Columns(column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19, column20, column21, column22);
}
