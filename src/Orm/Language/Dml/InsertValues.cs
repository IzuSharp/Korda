namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Appends one typed INSERT row of degree 1.</summary>
    public static InsertBuilder Values<T1>(
        this InsertBuilder command, Field<T1> value1) =>
        Values(command, [value1]);

    /// <summary>Appends one typed INSERT row of degree 2.</summary>
    public static InsertBuilder Values<T1, T2>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2) =>
        Values(command, [value1, value2]);

    /// <summary>Appends one typed INSERT row of degree 3.</summary>
    public static InsertBuilder Values<T1, T2, T3>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3) =>
        Values(command, [value1, value2, value3]);

    /// <summary>Appends one typed INSERT row of degree 4.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4) =>
        Values(command, [value1, value2, value3, value4]);

    /// <summary>Appends one typed INSERT row of degree 5.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5) =>
        Values(command, [value1, value2, value3, value4, value5]);

    /// <summary>Appends one typed INSERT row of degree 6.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6) =>
        Values(command, [value1, value2, value3, value4, value5, value6]);

    /// <summary>Appends one typed INSERT row of degree 7.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7]);

    /// <summary>Appends one typed INSERT row of degree 8.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8]);

    /// <summary>Appends one typed INSERT row of degree 9.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9]);

    /// <summary>Appends one typed INSERT row of degree 10.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10]);

    /// <summary>Appends one typed INSERT row of degree 11.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11]);

    /// <summary>Appends one typed INSERT row of degree 12.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12]);

    /// <summary>Appends one typed INSERT row of degree 13.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13]);

    /// <summary>Appends one typed INSERT row of degree 14.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14]);

    /// <summary>Appends one typed INSERT row of degree 15.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15)
        =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15]);

    /// <summary>Appends one typed INSERT row of degree 16.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16]);

    /// <summary>Appends one typed INSERT row of degree 17.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16, Field<T17> value17) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17]);

    /// <summary>Appends one typed INSERT row of degree 18.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
        T18>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16, Field<T17> value17, Field<T18> value18) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18]);

    /// <summary>Appends one typed INSERT row of degree 19.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
        T18, T19>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16, Field<T17> value17, Field<T18> value18, Field<T19> value19) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19]);

    /// <summary>Appends one typed INSERT row of degree 20.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
        T18, T19, T20>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16, Field<T17> value17, Field<T18> value18, Field<T19> value19, Field<T20> value20) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19, value20]);

    /// <summary>Appends one typed INSERT row of degree 21.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
        T18, T19, T20, T21>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16, Field<T17> value17, Field<T18> value18, Field<T19> value19, Field<T20> value20,
        Field<T21> value21) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19, value20, value21]);

    /// <summary>Appends one typed INSERT row of degree 22.</summary>
    public static InsertBuilder Values<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17,
        T18, T19, T20, T21, T22>(
        this InsertBuilder command, Field<T1> value1, Field<T2> value2, Field<T3> value3, Field<T4> value4,
        Field<T5> value5, Field<T6> value6, Field<T7> value7, Field<T8> value8, Field<T9> value9, Field<T10>
        value10, Field<T11> value11, Field<T12> value12, Field<T13> value13, Field<T14> value14, Field<T15> value15,
        Field<T16> value16, Field<T17> value17, Field<T18> value18, Field<T19> value19, Field<T20> value20,
        Field<T21> value21, Field<T22> value22) =>
        Values(command, [value1, value2, value3, value4, value5, value6, value7, value8, value9, value10, value11,
            value12, value13, value14, value15, value16, value17, value18, value19, value20, value21, value22]);
}
