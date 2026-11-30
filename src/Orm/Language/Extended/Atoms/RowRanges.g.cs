namespace Korda.Orm;

/// <summary>Range and membership operations for fixed and variable degree rows.</summary>
public static partial class ExtendedRowOperations
{
    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1>(this RowExpression<T1> value, RowExpression<T1> lower, RowExpression<T1> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1>(this RowExpression<T1> value, RowExpression<T1> lower, RowExpression<T1> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1>(this RowExpression<T1> value, RowExpression<T1> lower, RowExpression<T1> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1>(this RowExpression<T1> value, RowExpression<T1> lower, RowExpression<T1> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1>(this RowExpression<T1> value, params RowExpression<T1>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1>(this RowExpression<T1> value, params RowExpression<T1>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2>(this RowExpression<T1, T2> value, RowExpression<T1, T2> lower, RowExpression<T1, T2> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2>(this RowExpression<T1, T2> value, RowExpression<T1, T2> lower, RowExpression<T1, T2> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2>(this RowExpression<T1, T2> value, RowExpression<T1, T2> lower, RowExpression<T1, T2> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2>(this RowExpression<T1, T2> value, RowExpression<T1, T2> lower, RowExpression<T1, T2> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2>(this RowExpression<T1, T2> value, params RowExpression<T1, T2>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2>(this RowExpression<T1, T2> value, params RowExpression<T1, T2>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3>(this RowExpression<T1, T2, T3> value, RowExpression<T1, T2, T3> lower, RowExpression<T1, T2, T3> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3>(this RowExpression<T1, T2, T3> value, RowExpression<T1, T2, T3> lower, RowExpression<T1, T2, T3> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3>(this RowExpression<T1, T2, T3> value, RowExpression<T1, T2, T3> lower, RowExpression<T1, T2, T3> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3>(this RowExpression<T1, T2, T3> value, RowExpression<T1, T2, T3> lower, RowExpression<T1, T2, T3> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3>(this RowExpression<T1, T2, T3> value, params RowExpression<T1, T2, T3>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3>(this RowExpression<T1, T2, T3> value, params RowExpression<T1, T2, T3>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> value, RowExpression<T1, T2, T3, T4> lower, RowExpression<T1, T2, T3, T4> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> value, RowExpression<T1, T2, T3, T4> lower, RowExpression<T1, T2, T3, T4> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> value, RowExpression<T1, T2, T3, T4> lower, RowExpression<T1, T2, T3, T4> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> value, RowExpression<T1, T2, T3, T4> lower, RowExpression<T1, T2, T3, T4> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> value, params RowExpression<T1, T2, T3, T4>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> value, params RowExpression<T1, T2, T3, T4>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> value, RowExpression<T1, T2, T3, T4, T5> lower, RowExpression<T1, T2, T3, T4, T5> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> value, RowExpression<T1, T2, T3, T4, T5> lower, RowExpression<T1, T2, T3, T4, T5> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> value, RowExpression<T1, T2, T3, T4, T5> lower, RowExpression<T1, T2, T3, T4, T5> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> value, RowExpression<T1, T2, T3, T4, T5> lower, RowExpression<T1, T2, T3, T4, T5> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> value, params RowExpression<T1, T2, T3, T4, T5>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> value, params RowExpression<T1, T2, T3, T4, T5>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> value, RowExpression<T1, T2, T3, T4, T5, T6> lower, RowExpression<T1, T2, T3, T4, T5, T6> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> value, RowExpression<T1, T2, T3, T4, T5, T6> lower, RowExpression<T1, T2, T3, T4, T5, T6> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> value, RowExpression<T1, T2, T3, T4, T5, T6> lower, RowExpression<T1, T2, T3, T4, T5, T6> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> value, RowExpression<T1, T2, T3, T4, T5, T6> lower, RowExpression<T1, T2, T3, T4, T5, T6> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> value, params RowExpression<T1, T2, T3, T4, T5, T6>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> value, params RowExpression<T1, T2, T3, T4, T5, T6>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> value, RowExpression<T1, T2, T3, T4, T5, T6, T7> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> value, RowExpression<T1, T2, T3, T4, T5, T6, T7> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> value, RowExpression<T1, T2, T3, T4, T5, T6, T7> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> value, RowExpression<T1, T2, T3, T4, T5, T6, T7> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> value, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> lower, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> value, params RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);

    /// <summary>Applies Between to compatible row endpoints.</summary>
    public static Condition Between(this RowExpressionN value, RowExpressionN lower, RowExpressionN upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, false);

    /// <summary>Applies NotBetween to compatible row endpoints.</summary>
    public static Condition NotBetween(this RowExpressionN value, RowExpressionN lower, RowExpressionN upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, false, true);

    /// <summary>Applies BetweenSymmetric to compatible row endpoints.</summary>
    public static Condition BetweenSymmetric(this RowExpressionN value, RowExpressionN lower, RowExpressionN upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, false);

    /// <summary>Applies NotBetweenSymmetric to compatible row endpoints.</summary>
    public static Condition NotBetweenSymmetric(this RowExpressionN value, RowExpressionN lower, RowExpressionN upper) =>
        RowRange(value.Node, value.Captured, lower.Node, lower.Captured, upper.Node, upper.Captured, true, true);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition In(this RowExpressionN value, params RowExpressionN[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), false);

    /// <summary>Tests membership against an ordered list of compatible SQL rows.</summary>
    public static Condition NotIn(this RowExpressionN value, params RowExpressionN[] rows) =>
        RowList(value.Node, value.Captured, rows.Select(r => (r.Node, r.Captured)), true);
}
