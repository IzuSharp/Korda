namespace Korda.Orm;

public partial class WithClause
{
    /// <summary>Begins a keyed command with a runtime sequence of target columns.</summary>
    public KeyedMergeColumnsN MergeInto(Table target, params IField[] columns) => new(target, columns) { Prefix = this };

    /// <summary>Begins a keyed command with a collection of target columns.</summary>
    public KeyedMergeColumnsN MergeInto(Table target, IEnumerable<IField> columns) => MergeInto(target, columns.ToArray());

    /// <summary>Begins a keyed MERGE with 1 typed target column.</summary>
    public KeyedMergeColumns<T1> MergeInto<T1>(
        Table target, Field<T1> column1) =>
        new(target, [column1]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 2 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2> MergeInto<T1, T2>(
        Table target, Field<T1> column1, Field<T2> column2) =>
        new(target, [column1, column2]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 3 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3> MergeInto<T1, T2, T3>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3) =>
        new(target, [column1, column2, column3]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 4 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4> MergeInto<T1, T2, T3, T4>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4) =>
        new(target, [column1, column2, column3, column4]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 5 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5> MergeInto<T1, T2, T3, T4, T5>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5) =>
        new(target, [column1, column2, column3, column4, column5]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 6 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6> MergeInto<T1, T2, T3, T4, T5, T6>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6) =>
        new(target, [column1, column2, column3, column4, column5, column6]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 7 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7> MergeInto<T1, T2, T3, T4, T5, T6, T7>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 8 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 9 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 10 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 11 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 12 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 13 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 14 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 15 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 16 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 17 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 18 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 19 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 20 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
        Field<T20> column20) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19, column20]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 21 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
        Field<T20> column20, Field<T21> column21) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19, column20, column21]) { Prefix = this };

    /// <summary>Begins a keyed MERGE with 22 typed target columns.</summary>
    public KeyedMergeColumns<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> MergeInto<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
        Table target, Field<T1> column1, Field<T2> column2, Field<T3> column3,
        Field<T4> column4, Field<T5> column5, Field<T6> column6, Field<T7> column7,
        Field<T8> column8, Field<T9> column9, Field<T10> column10, Field<T11> column11,
        Field<T12> column12, Field<T13> column13, Field<T14> column14, Field<T15> column15,
        Field<T16> column16, Field<T17> column17, Field<T18> column18, Field<T19> column19,
        Field<T20> column20, Field<T21> column21, Field<T22> column22) =>
        new(target, [column1, column2, column3, column4, column5, column6, column7, column8,
        column9, column10, column11, column12, column13, column14, column15, column16,
        column17, column18, column19, column20, column21, column22]) { Prefix = this };
}
