namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Constructs a row from an explicitly ordered, runtime-sized field list.</summary>
    public static RowExpressionN Row(params IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        // Capture one field sequence for both the node and its parameter sidecar.
        IField[] snapshot = (IField[])fields.Clone();
        return new(RowSemantics.Row(snapshot), RowSemantics.Captures(snapshot), [.. snapshot]);
    }
}

/// <summary>Predicates for SQL rows whose component count is known at construction time.</summary>
public static partial class ExtendedRowOperations
{
    /// <summary>Tests SQL row equality.</summary>
    public static Condition Eq(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.Eq);

    /// <summary>Tests SQL row inequality.</summary>
    public static Condition Ne(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.Ne);

    /// <summary>Tests whether a row sorts before another row.</summary>
    public static Condition Lt(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.Lt);

    /// <summary>Tests whether a row sorts before or is equal to another row.</summary>
    public static Condition Le(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.Le);

    /// <summary>Tests whether a row sorts after another row.</summary>
    public static Condition Gt(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.Gt);

    /// <summary>Tests whether a row sorts after or is equal to another row.</summary>
    public static Condition Ge(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.Ge);

    /// <summary>Tests whether the rows differ, comparing NULLs as equal.</summary>
    public static Condition IsDistinctFrom(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.IsDistinctFrom);

    /// <summary>Tests whether the rows agree, comparing NULLs as equal.</summary>
    public static Condition IsNotDistinctFrom(this RowExpressionN left, RowExpressionN right) =>
        Compare(left, right, ComparisonKind.IsNotDistinctFrom);

    /// <summary>Tests whether all components are NULL.</summary>
    public static Condition IsNull(this RowExpressionN row) => RowSemantics.NullTest(row.Node, row.Captured, false);

    /// <summary>Tests whether all components are non-NULL.</summary>
    public static Condition IsNotNull(this RowExpressionN row) => RowSemantics.NullTest(row.Node, row.Captured, true);

    /// <summary>Tests membership in a query with a matching scalar-column shape.</summary>
    public static Condition In(this RowExpressionN row, Query<DynamicRecord> query) =>
        RowSemantics.In(row.Node, row.Captured, query, false);

    /// <summary>Tests SQL NOT IN using the query's ordered scalar-column shape.</summary>
    public static Condition NotIn(this RowExpressionN row, Query<DynamicRecord> query) =>
        RowSemantics.In(row.Node, row.Captured, query, true);

    private static Condition Compare(RowExpressionN left, RowExpressionN right, ComparisonKind kind) =>
        RowSemantics.Compare(left.Node, left.Captured, kind, right.Node, right.Captured);
}
