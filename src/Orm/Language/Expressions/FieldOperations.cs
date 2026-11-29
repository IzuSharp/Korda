// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// Field, CompareCondition, Eq. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

/// <summary>Builds typed SQL predicates, casts and field modifiers.</summary>
public static partial class FieldOperations
{
    /// <summary>Compares two operands using SQL Eq semantics.</summary>
    public static Condition Eq<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.Eq);

    /// <summary>Compares two operands using SQL Eq semantics.</summary>
    public static Condition Eq<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.Eq);

    /// <summary>Compares two operands using SQL Eq semantics.</summary>
    public static Condition Eq<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.Eq);

    /// <summary>Compares two operands using SQL Ne semantics.</summary>
    public static Condition Ne<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.Ne);

    /// <summary>Compares two operands using SQL Ne semantics.</summary>
    public static Condition Ne<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.Ne);

    /// <summary>Compares two operands using SQL Ne semantics.</summary>
    public static Condition Ne<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.Ne);

    /// <summary>Compares two operands using SQL Lt semantics.</summary>
    public static Condition Lt<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.Lt);

    /// <summary>Compares two operands using SQL Lt semantics.</summary>
    public static Condition Lt<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.Lt);

    /// <summary>Compares two operands using SQL Lt semantics.</summary>
    public static Condition Lt<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.Lt);

    /// <summary>Compares two operands using SQL Le semantics.</summary>
    public static Condition Le<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.Le);

    /// <summary>Compares two operands using SQL Le semantics.</summary>
    public static Condition Le<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.Le);

    /// <summary>Compares two operands using SQL Le semantics.</summary>
    public static Condition Le<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.Le);

    /// <summary>Compares two operands using SQL Gt semantics.</summary>
    public static Condition Gt<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.Gt);

    /// <summary>Compares two operands using SQL Gt semantics.</summary>
    public static Condition Gt<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.Gt);

    /// <summary>Compares two operands using SQL Gt semantics.</summary>
    public static Condition Gt<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.Gt);

    /// <summary>Compares two operands using SQL Ge semantics.</summary>
    public static Condition Ge<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.Ge);

    /// <summary>Compares two operands using SQL Ge semantics.</summary>
    public static Condition Ge<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.Ge);

    /// <summary>Compares two operands using SQL Ge semantics.</summary>
    public static Condition Ge<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.Ge);

    /// <summary>Compares two operands using SQL IsDistinctFrom semantics.</summary>
    public static Condition IsDistinctFrom<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.IsDistinctFrom);

    /// <summary>Compares two operands using SQL IsDistinctFrom semantics.</summary>
    public static Condition IsDistinctFrom<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.IsDistinctFrom);

    /// <summary>Compares two operands using SQL IsDistinctFrom semantics.</summary>
    public static Condition IsDistinctFrom<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.IsDistinctFrom);

    /// <summary>Compares two operands using SQL IsNotDistinctFrom semantics.</summary>
    public static Condition IsNotDistinctFrom<T>(this Field<T> left, T right) =>
        Comparison(left, ExpressionOperand.Capture(right, left.Type), ComparisonKind.IsNotDistinctFrom);

    /// <summary>Compares two operands using SQL IsNotDistinctFrom semantics.</summary>
    public static Condition IsNotDistinctFrom<T>(this Field<T> left, Param<T> right) =>
        Comparison(left, ExpressionOperand.Parameter(right), ComparisonKind.IsNotDistinctFrom);

    /// <summary>Compares two operands using SQL IsNotDistinctFrom semantics.</summary>
    public static Condition IsNotDistinctFrom<T>(this Field<T> left, Field<T> right) =>
        Comparison(left, right, ComparisonKind.IsNotDistinctFrom);

    private static Condition Comparison<T>(Field<T> left, Field<T> right, ComparisonKind comparison) =>
        new(SqlSemanticBuilder.CheckedCompare(comparison, left.Node, left.TypeDescriptor, right.Node, right.TypeDescriptor),
            ParameterValues.MergeCaptured(left.Captured, right.Captured));

    /// <summary>Tests whether the field is NULL.</summary>
    public static Condition IsNull<T>(this Field<T> value) =>
        new(SqlSemanticBuilder.NullTest(value.Node, false), value.Captured);

    /// <summary>Tests whether the field is non-NULL.</summary>
    public static Condition IsNotNull<T>(this Field<T> value) =>
        new(SqlSemanticBuilder.NullTest(value.Node, true), value.Captured);

    /// <summary>Declares an output alias while preserving type, conversion and captured values.</summary>
    public static Field<T> As<T>(this Field<T> value, string alias) =>
        new(value.Type, SqlSemanticBuilder.Alias(value.Node, alias), value.Captured) { DeclaredComment = value.DeclaredComment };

    /// <summary>Defines a sort key with explicit NULL positioning.</summary>
    public static SortField Asc<T>(this Field<T> value, NullOrder nulls = NullOrder.Unspecified) =>
        Order(value, SortDirection.Ascending, nulls);

    /// <summary>Defines a sort key with explicit NULL positioning.</summary>
    public static SortField Desc<T>(this Field<T> value, NullOrder nulls = NullOrder.Unspecified) =>
        Order(value, SortDirection.Descending, nulls);

    private static SortField Order<T>(Field<T> value, SortDirection direction, NullOrder nulls)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Enum.IsDefined(nulls))
            throw Diagnostics.Range("KORM-QUERY-002", nameof(nulls), "Unknown NULL ordering.");
        return new(value, direction, nulls);
    }

    /// <summary>Changes the declared SQL representation using a registered explicit cast.</summary>
    public static Field<TTarget> Cast<TSource, TTarget>(this Field<TSource> value, SqlType<TTarget> target) =>
        new(target, SqlSemanticBuilder.ExplicitCast(value.Node, value.TypeDescriptor, target.Descriptor), value.Captured);

    /// <summary>Lifts a value field to nullable while preserving its SQL expression.</summary>
    public static Field<T?> Nullable<T>(this Field<T> value) where T : struct =>
        ExpressionOperand.WithType(SqlTypes.Nullable(value.Type), value);

    /// <summary>Lifts a reference field to nullable while preserving its SQL expression.</summary>
    public static Field<T?> NullableReference<T>(this Field<T> value) where T : class =>
        ExpressionOperand.WithType(SqlTypes.NullableReference(value.Type), value);
}
