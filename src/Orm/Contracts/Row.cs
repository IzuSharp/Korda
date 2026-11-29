namespace Korda.Orm;

/// <summary>A typed SQL row of degree 1.</summary>
public readonly record struct Row<T1>(
    T1 Value1);

/// <summary>A typed SQL row of degree 2.</summary>
public readonly record struct Row<T1, T2>(
    T1 Value1, T2 Value2);

/// <summary>A typed SQL row of degree 3.</summary>
public readonly record struct Row<T1, T2, T3>(
    T1 Value1, T2 Value2, T3 Value3);

/// <summary>A typed SQL row of degree 4.</summary>
public readonly record struct Row<T1, T2, T3, T4>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4);

/// <summary>A typed SQL row of degree 5.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5);

/// <summary>A typed SQL row of degree 6.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6);

/// <summary>A typed SQL row of degree 7.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7);

/// <summary>A typed SQL row of degree 8.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8);

/// <summary>A typed SQL row of degree 9.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9);

/// <summary>A typed SQL row of degree 10.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10);

/// <summary>A typed SQL row of degree 11.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11);

/// <summary>A typed SQL row of degree 12.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12);

/// <summary>A typed SQL row of degree 13.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13);

/// <summary>A typed SQL row of degree 14.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14);

/// <summary>A typed SQL row of degree 15.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15);

/// <summary>A typed SQL row of degree 16.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16);

/// <summary>A typed SQL row of degree 17.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16, T17 Value17);

/// <summary>A typed SQL row of degree 18.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16, T17 Value17, T18
    Value18);

/// <summary>A typed SQL row of degree 19.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16, T17 Value17, T18
    Value18, T19 Value19);

/// <summary>A typed SQL row of degree 20.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16, T17 Value17, T18
    Value18, T19 Value19, T20 Value20);

/// <summary>A typed SQL row of degree 21.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16, T17 Value17, T18
    Value18, T19 Value19, T20 Value20, T21 Value21);

/// <summary>A typed SQL row of degree 22.</summary>
public readonly record struct Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(
    T1 Value1, T2 Value2, T3 Value3, T4 Value4, T5 Value5, T6 Value6, T7 Value7, T8 Value8, T9 Value9, T10
    Value10, T11 Value11, T12 Value12, T13 Value13, T14 Value14, T15 Value15, T16 Value16, T17 Value17, T18
    Value18, T19 Value19, T20 Value20, T21 Value21, T22 Value22);
