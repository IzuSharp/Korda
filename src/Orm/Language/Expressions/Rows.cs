// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// RowImpl1..8, RowCondition, RowIsNull. Independently implemented for immutable C# handles and frozen parameters.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs a typed SQL row of degree 1.</summary>
    public static RowExpression<T1> Row<T1>(Field<T1> f1)
    {
        ImmutableArray<IField> fields = [f1];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 2.</summary>
    public static RowExpression<T1, T2> Row<T1, T2>(Field<T1> f1, Field<T2> f2)
    {
        ImmutableArray<IField> fields = [f1, f2];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 3.</summary>
    public static RowExpression<T1, T2, T3> Row<T1, T2, T3>(Field<T1> f1, Field<T2> f2, Field<T3> f3)
    {
        ImmutableArray<IField> fields = [f1, f2, f3];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 4.</summary>
    public static RowExpression<T1, T2, T3, T4> Row<T1, T2, T3, T4>(Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4)
    {
        ImmutableArray<IField> fields = [f1, f2, f3, f4];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 5.</summary>
    public static RowExpression<T1, T2, T3, T4, T5> Row<T1, T2, T3, T4, T5>(Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5)
    {
        ImmutableArray<IField> fields = [f1, f2, f3, f4, f5];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 6.</summary>
    public static RowExpression<T1, T2, T3, T4, T5, T6> Row<T1, T2, T3, T4, T5, T6>(Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6)
    {
        ImmutableArray<IField> fields = [f1, f2, f3, f4, f5, f6];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 7.</summary>
    public static RowExpression<T1, T2, T3, T4, T5, T6, T7> Row<T1, T2, T3, T4, T5, T6, T7>(Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7)
    {
        ImmutableArray<IField> fields = [f1, f2, f3, f4, f5, f6, f7];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }

    /// <summary>Constructs a typed SQL row of degree 8.</summary>
    public static RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> Row<T1, T2, T3, T4, T5, T6, T7, T8>(Field<T1> f1, Field<T2> f2, Field<T3> f3, Field<T4> f4, Field<T5> f5, Field<T6> f6, Field<T7> f7, Field<T8> f8)
    {
        ImmutableArray<IField> fields = [f1, f2, f3, f4, f5, f6, f7, f8];
        return new(RowSemantics.Row(fields.AsSpan()), RowSemantics.Captures(fields.AsSpan()), fields);
    }
}

/// <summary>Builds SQL row predicates without decomposing row comparisons.</summary>
public static partial class RowOperations
{
    /// <summary>Compares 1 ordered component with a matching SQL row.</summary>
    public static Condition Eq<T1>(this RowExpression<T1> left, RowExpression<T1> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1>(this RowExpression<T1> left, Row<T1> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 1 ordered component with a matching SQL row.</summary>
    public static Condition Ne<T1>(this RowExpression<T1> left, RowExpression<T1> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1>(this RowExpression<T1> left, Row<T1> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 1 ordered component with a matching SQL row.</summary>
    public static Condition Lt<T1>(this RowExpression<T1> left, RowExpression<T1> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1>(this RowExpression<T1> left, Row<T1> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 1 ordered component with a matching SQL row.</summary>
    public static Condition Le<T1>(this RowExpression<T1> left, RowExpression<T1> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1>(this RowExpression<T1> left, Row<T1> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 1 ordered component with a matching SQL row.</summary>
    public static Condition Gt<T1>(this RowExpression<T1> left, RowExpression<T1> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1>(this RowExpression<T1> left, Row<T1> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 1 ordered component with a matching SQL row.</summary>
    public static Condition Ge<T1>(this RowExpression<T1> left, RowExpression<T1> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1>(this RowExpression<T1> left, Row<T1> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1> Values<T1>(RowExpression<T1> left, Row<T1> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1>(this RowExpression<T1> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1>(this RowExpression<T1> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1>(this RowExpression<T1> row, Query<T1> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1>(this RowExpression<T1> row, Query<T1> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 2 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2>(this RowExpression<T1, T2> left, RowExpression<T1, T2> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2>(this RowExpression<T1, T2> left, Row<T1, T2> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 2 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2>(this RowExpression<T1, T2> left, RowExpression<T1, T2> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2>(this RowExpression<T1, T2> left, Row<T1, T2> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 2 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2>(this RowExpression<T1, T2> left, RowExpression<T1, T2> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2>(this RowExpression<T1, T2> left, Row<T1, T2> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 2 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2>(this RowExpression<T1, T2> left, RowExpression<T1, T2> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2>(this RowExpression<T1, T2> left, Row<T1, T2> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 2 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2>(this RowExpression<T1, T2> left, RowExpression<T1, T2> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2>(this RowExpression<T1, T2> left, Row<T1, T2> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 2 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2>(this RowExpression<T1, T2> left, RowExpression<T1, T2> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2>(this RowExpression<T1, T2> left, Row<T1, T2> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2> Values<T1, T2>(RowExpression<T1, T2> left, Row<T1, T2> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2>(this RowExpression<T1, T2> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2>(this RowExpression<T1, T2> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2>(this RowExpression<T1, T2> row, Query<Row<T1, T2>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2>(this RowExpression<T1, T2> row, Query<Row<T1, T2>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 3 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2, T3>(this RowExpression<T1, T2, T3> left, RowExpression<T1, T2, T3> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2, T3>(this RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 3 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2, T3>(this RowExpression<T1, T2, T3> left, RowExpression<T1, T2, T3> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2, T3>(this RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 3 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2, T3>(this RowExpression<T1, T2, T3> left, RowExpression<T1, T2, T3> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2, T3>(this RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 3 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2, T3>(this RowExpression<T1, T2, T3> left, RowExpression<T1, T2, T3> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2, T3>(this RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 3 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2, T3>(this RowExpression<T1, T2, T3> left, RowExpression<T1, T2, T3> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2, T3>(this RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 3 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2, T3>(this RowExpression<T1, T2, T3> left, RowExpression<T1, T2, T3> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2, T3>(this RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2, T3> Values<T1, T2, T3>(RowExpression<T1, T2, T3> left, Row<T1, T2, T3> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type),
            ExpressionOperand.Capture(right.Value3, ((Field<T3>)left.Fields[2]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2, T3>(this RowExpression<T1, T2, T3> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2, T3>(this RowExpression<T1, T2, T3> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2, T3>(this RowExpression<T1, T2, T3> row, Query<Row<T1, T2, T3>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2, T3>(this RowExpression<T1, T2, T3> row, Query<Row<T1, T2, T3>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 4 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, RowExpression<T1, T2, T3, T4> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 4 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, RowExpression<T1, T2, T3, T4> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 4 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, RowExpression<T1, T2, T3, T4> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 4 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, RowExpression<T1, T2, T3, T4> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 4 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, RowExpression<T1, T2, T3, T4> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 4 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, RowExpression<T1, T2, T3, T4> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2, T3, T4> Values<T1, T2, T3, T4>(RowExpression<T1, T2, T3, T4> left, Row<T1, T2, T3, T4> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type),
            ExpressionOperand.Capture(right.Value3, ((Field<T3>)left.Fields[2]).Type),
            ExpressionOperand.Capture(right.Value4, ((Field<T4>)left.Fields[3]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> row, Query<Row<T1, T2, T3, T4>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> row, Query<Row<T1, T2, T3, T4>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 5 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, RowExpression<T1, T2, T3, T4, T5> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 5 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, RowExpression<T1, T2, T3, T4, T5> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 5 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, RowExpression<T1, T2, T3, T4, T5> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 5 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, RowExpression<T1, T2, T3, T4, T5> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 5 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, RowExpression<T1, T2, T3, T4, T5> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 5 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, RowExpression<T1, T2, T3, T4, T5> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2, T3, T4, T5> Values<T1, T2, T3, T4, T5>(RowExpression<T1, T2, T3, T4, T5> left, Row<T1, T2, T3, T4, T5> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type),
            ExpressionOperand.Capture(right.Value3, ((Field<T3>)left.Fields[2]).Type),
            ExpressionOperand.Capture(right.Value4, ((Field<T4>)left.Fields[3]).Type),
            ExpressionOperand.Capture(right.Value5, ((Field<T5>)left.Fields[4]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> row, Query<Row<T1, T2, T3, T4, T5>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> row, Query<Row<T1, T2, T3, T4, T5>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 6 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, RowExpression<T1, T2, T3, T4, T5, T6> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 6 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, RowExpression<T1, T2, T3, T4, T5, T6> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 6 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, RowExpression<T1, T2, T3, T4, T5, T6> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 6 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, RowExpression<T1, T2, T3, T4, T5, T6> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 6 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, RowExpression<T1, T2, T3, T4, T5, T6> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 6 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, RowExpression<T1, T2, T3, T4, T5, T6> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2, T3, T4, T5, T6> Values<T1, T2, T3, T4, T5, T6>(RowExpression<T1, T2, T3, T4, T5, T6> left, Row<T1, T2, T3, T4, T5, T6> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type),
            ExpressionOperand.Capture(right.Value3, ((Field<T3>)left.Fields[2]).Type),
            ExpressionOperand.Capture(right.Value4, ((Field<T4>)left.Fields[3]).Type),
            ExpressionOperand.Capture(right.Value5, ((Field<T5>)left.Fields[4]).Type),
            ExpressionOperand.Capture(right.Value6, ((Field<T6>)left.Fields[5]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> row, Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> row, Query<Row<T1, T2, T3, T4, T5, T6>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 7 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, RowExpression<T1, T2, T3, T4, T5, T6, T7> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 7 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, RowExpression<T1, T2, T3, T4, T5, T6, T7> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 7 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, RowExpression<T1, T2, T3, T4, T5, T6, T7> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 7 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, RowExpression<T1, T2, T3, T4, T5, T6, T7> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 7 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, RowExpression<T1, T2, T3, T4, T5, T6, T7> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 7 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, RowExpression<T1, T2, T3, T4, T5, T6, T7> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2, T3, T4, T5, T6, T7> Values<T1, T2, T3, T4, T5, T6, T7>(RowExpression<T1, T2, T3, T4, T5, T6, T7> left, Row<T1, T2, T3, T4, T5, T6, T7> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type),
            ExpressionOperand.Capture(right.Value3, ((Field<T3>)left.Fields[2]).Type),
            ExpressionOperand.Capture(right.Value4, ((Field<T4>)left.Fields[3]).Type),
            ExpressionOperand.Capture(right.Value5, ((Field<T5>)left.Fields[4]).Type),
            ExpressionOperand.Capture(right.Value6, ((Field<T6>)left.Fields[5]).Type),
            ExpressionOperand.Capture(right.Value7, ((Field<T7>)left.Fields[6]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> row, Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> row, Query<Row<T1, T2, T3, T4, T5, T6, T7>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    /// <summary>Compares 8 ordered components with a matching SQL row.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Eq, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        left.Eq(Values(left, right));

    /// <summary>Compares 8 ordered components with a matching SQL row.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ne, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        left.Ne(Values(left, right));

    /// <summary>Compares 8 ordered components with a matching SQL row.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Lt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        left.Lt(Values(left, right));

    /// <summary>Compares 8 ordered components with a matching SQL row.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Le, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        left.Le(Values(left, right));

    /// <summary>Compares 8 ordered components with a matching SQL row.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Gt, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        left.Gt(Values(left, right));

    /// <summary>Compares 8 ordered components with a matching SQL row.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        RowSemantics.Compare(left.Node, left.Captured, ComparisonKind.Ge, right.Node, right.Captured);

    /// <summary>Captures each CLR row component using the corresponding left field type.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        left.Ge(Values(left, right));

    private static RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> Values<T1, T2, T3, T4, T5, T6, T7, T8>(RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, Row<T1, T2, T3, T4, T5, T6, T7, T8> right) =>
        Sql.Row(ExpressionOperand.Capture(right.Value1, ((Field<T1>)left.Fields[0]).Type),
            ExpressionOperand.Capture(right.Value2, ((Field<T2>)left.Fields[1]).Type),
            ExpressionOperand.Capture(right.Value3, ((Field<T3>)left.Fields[2]).Type),
            ExpressionOperand.Capture(right.Value4, ((Field<T4>)left.Fields[3]).Type),
            ExpressionOperand.Capture(right.Value5, ((Field<T5>)left.Fields[4]).Type),
            ExpressionOperand.Capture(right.Value6, ((Field<T6>)left.Fields[5]).Type),
            ExpressionOperand.Capture(right.Value7, ((Field<T7>)left.Fields[6]).Type),
            ExpressionOperand.Capture(right.Value8, ((Field<T8>)left.Fields[7]).Type));

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNull<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests each row component independently for the requested NULL state.</summary>
    public static Condition IsNotNull<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row) =>
        RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition In<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row, Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests row membership in a query of matching degree.</summary>
    public static Condition NotIn<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> row, Query<Row<T1, T2, T3, T4, T5, T6, T7, T8>> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);
}
