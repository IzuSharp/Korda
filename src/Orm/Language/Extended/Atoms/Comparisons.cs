using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A range with its upper endpoint outstanding.</summary>
public sealed class BetweenAndStep<T>
{
    private readonly Field<T> value, lower;
    private readonly bool symmetric, negated;

    internal SqlType<T> OperandType => value.Type;

    internal BetweenAndStep(Field<T> value, Field<T> lower, bool symmetric, bool negated) =>
        (this.value, this.lower, this.symmetric, this.negated) = (value, lower, symmetric, negated);

    /// <summary>Completes the predicate with a bound upper endpoint.</summary>
    public Condition And(T upper) => And(ExpressionOperand.Capture(upper, value.Type));

    /// <summary>Completes the predicate with a typed upper endpoint.</summary>
    public Condition And(Field<T> upper)
    {
        var ordinary = SqlSemanticBuilder.CheckedBetween(value.Node, value.TypeDescriptor, lower.Node, lower.TypeDescriptor,
            upper.Node, upper.TypeDescriptor, negated);
        SqlNode node = ordinary;
        if (symmetric)
        {
            node = new PredicateNode(PredicateOperation.BetweenSymmetric, [value.Node, lower.Node, upper.Node], PatternQuantifier.One, null);
            if (negated) node = SqlSemanticBuilder.Not(node);
        }
        return new(node, ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(value.Captured, lower.Captured), upper.Captured));
    }
}

/// <summary>A one-dimensional SQL array with its element metadata and comparison quantifier.</summary>
public sealed class QuantifiedArray<T>
{
    internal IFieldPayload Array { get; }
    internal SqlType<T> Element { get; }
    internal Quantifier Quantifier { get; }
    internal QuantifiedArray(IFieldPayload array, SqlType<T> element, Quantifier quantifier) =>
        (Array, Element, Quantifier) = (array, element, quantifier);
}

public static partial class Sql
{
    /// <summary>Uses SQL ANY over an array-valued field.</summary>
    public static QuantifiedArray<T> Any<TArray,T>(SqlArrayType<TArray,T> array, Field<TArray> value) =>
        QuantifiedArray(array, value, Quantifier.Any);

    /// <summary>Uses SQL ANY over a fixed array constructor of scalar fields.</summary>
    public static QuantifiedArray<T> Any<T>(SqlType<T> element, params Field<T>[] fields) =>
        Any(ArrayType(element), Array(ArrayType(element), fields));

    /// <summary>Captures the entire array once for SQL ANY.</summary>
    public static QuantifiedArray<T> Any<T>(SqlType<T> element, params T[] values) =>
        Any(ArrayType(element), ArrayType(element).Value(SqlArray<T>.Create(element, values)));

    /// <summary>Uses SQL ALL over an array-valued field.</summary>
    public static QuantifiedArray<T> All<TArray,T>(SqlArrayType<TArray,T> array, Field<TArray> value) =>
        QuantifiedArray(array, value, Quantifier.All);

    /// <summary>Uses SQL ALL over a fixed array constructor of scalar fields.</summary>
    public static QuantifiedArray<T> All<T>(SqlType<T> element, params Field<T>[] fields) =>
        All(ArrayType(element), Array(ArrayType(element), fields));

    /// <summary>Captures the entire array once for SQL ALL.</summary>
    public static QuantifiedArray<T> All<T>(SqlType<T> element, params T[] values) =>
        All(ArrayType(element), ArrayType(element).Value(SqlArray<T>.Create(element, values)));

    private static QuantifiedArray<T> QuantifiedArray<TArray,T>(SqlArrayType<TArray,T> type, Field<TArray> value, Quantifier quantifier)
    {
        SqlSemanticBuilder.RequireMatch(type.Type.Descriptor, value.TypeDescriptor, "Quantified.Array");
        return new(value, type.Element, quantifier);
    }
}

/// <summary>SQL ranges, quantified comparisons and explicit field-list membership.</summary>
public static partial class ExtendedRowOperations
{
    /// <summary>Starts an inclusive Between predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> Between<T>(this Field<T> value, T lower) =>
        new(value, ExpressionOperand.Capture(lower, value.Type), false, false);

    /// <summary>Starts an inclusive Between predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> Between<T>(this Field<T> value, Field<T> lower) =>
        new(value, lower, false, false);

    /// <summary>Starts an inclusive NotBetween predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> NotBetween<T>(this Field<T> value, T lower) =>
        new(value, ExpressionOperand.Capture(lower, value.Type), false, true);

    /// <summary>Starts an inclusive NotBetween predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> NotBetween<T>(this Field<T> value, Field<T> lower) =>
        new(value, lower, false, true);

    /// <summary>Starts an inclusive BetweenSymmetric predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> BetweenSymmetric<T>(this Field<T> value, T lower) =>
        new(value, ExpressionOperand.Capture(lower, value.Type), true, false);

    /// <summary>Tests a range whose endpoints may occur in either order.</summary>
    public static Condition BetweenSymmetric<T>(this Field<T> value, T lower, T upper) =>
        BetweenSymmetric(value, lower).And(upper);

    /// <summary>Starts an inclusive BetweenSymmetric predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> BetweenSymmetric<T>(this Field<T> value, Field<T> lower) =>
        new(value, lower, true, false);

    /// <summary>Tests a range whose endpoints may occur in either order.</summary>
    public static Condition BetweenSymmetric<T>(this Field<T> value, Field<T> lower, Field<T> upper) =>
        BetweenSymmetric(value, lower).And(upper);

    /// <summary>Starts an inclusive NotBetweenSymmetric predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> NotBetweenSymmetric<T>(this Field<T> value, T lower) =>
        new(value, ExpressionOperand.Capture(lower, value.Type), true, true);

    /// <summary>Tests a range whose endpoints may occur in either order.</summary>
    public static Condition NotBetweenSymmetric<T>(this Field<T> value, T lower, T upper) =>
        NotBetweenSymmetric(value, lower).And(upper);

    /// <summary>Starts an inclusive NotBetweenSymmetric predicate with a typed lower bound.</summary>
    public static BetweenAndStep<T> NotBetweenSymmetric<T>(this Field<T> value, Field<T> lower) =>
        new(value, lower, true, true);

    /// <summary>Tests a range whose endpoints may occur in either order.</summary>
    public static Condition NotBetweenSymmetric<T>(this Field<T> value, Field<T> lower, Field<T> upper) =>
        NotBetweenSymmetric(value, lower).And(upper);

    /// <summary>Compares a field with a quantified SQL array.</summary>
    public static Condition Eq<T>(this Field<T> left, QuantifiedArray<T> right) =>
        ArrayComparison(left, right, ComparisonKind.Eq);

    /// <summary>Compares a field with a quantified SQL array.</summary>
    public static Condition Ne<T>(this Field<T> left, QuantifiedArray<T> right) =>
        ArrayComparison(left, right, ComparisonKind.Ne);

    /// <summary>Compares a field with a quantified SQL array.</summary>
    public static Condition Lt<T>(this Field<T> left, QuantifiedArray<T> right) =>
        ArrayComparison(left, right, ComparisonKind.Lt);

    /// <summary>Compares a field with a quantified SQL array.</summary>
    public static Condition Le<T>(this Field<T> left, QuantifiedArray<T> right) =>
        ArrayComparison(left, right, ComparisonKind.Le);

    /// <summary>Compares a field with a quantified SQL array.</summary>
    public static Condition Gt<T>(this Field<T> left, QuantifiedArray<T> right) =>
        ArrayComparison(left, right, ComparisonKind.Gt);

    /// <summary>Compares a field with a quantified SQL array.</summary>
    public static Condition Ge<T>(this Field<T> left, QuantifiedArray<T> right) =>
        ArrayComparison(left, right, ComparisonKind.Ge);
}

public static partial class ExtendedRowOperations
{
    internal static Condition ArrayComparison<T>(Field<T> left, QuantifiedArray<T> right, ComparisonKind op)
    {
        SqlSemanticBuilder.RequireMatch(left.TypeDescriptor, right.Element.Descriptor, "Quantified.Element", allowNullablePair: true);
        if (SqlSemanticBuilder.EffectiveConversion(left.Node) is not null) throw SqlSemanticBuilder.TypeMismatch("Quantified.Element.ConversionId");
        if (op is not (ComparisonKind.Eq or ComparisonKind.Ne)) SqlSemanticBuilder.RequireOrderable(left.TypeDescriptor);
        return new(new QuantifiedComparisonNode(op, left.Node, right.Quantifier, ComparisonSource.Array, right.Array.Node, 1, [left.TypeDescriptor]),
            ParameterValues.MergeCaptured(left.Captured, right.Array.Captured));
    }

    internal static Condition RowRange(RowValueNode value, ParameterValues captures, RowValueNode lower, ParameterValues first,
        RowValueNode upper, ParameterValues last, bool symmetric, bool negated)
    {
        SqlSemanticBuilder.CheckedRowComparison(ComparisonKind.Le, value, lower);
        SqlSemanticBuilder.CheckedRowComparison(ComparisonKind.Le, value, upper);
        SqlNode node = symmetric ? new PredicateNode(PredicateOperation.BetweenSymmetric, [value, lower, upper], PatternQuantifier.One, null)
            : new BetweenNode(value, lower, upper, false);
        return new(negated ? SqlSemanticBuilder.Not(node) : node, ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(captures, first), last));
    }

    internal static Condition RowList(RowValueNode value, ParameterValues captures, IEnumerable<(RowValueNode, ParameterValues)> rows, bool negated)
    {
        var items = ImmutableArray.CreateBuilder<SqlNode>();
        items.Add(value);
        foreach (var (row, sidecar) in rows)
        {
            SqlSemanticBuilder.CheckedRowComparison(ComparisonKind.Eq, value, row);
            items.Add(row);
            captures = ParameterValues.MergeCaptured(captures, sidecar);
        }
        if (items.Count == 1) return negated ? Sql.True() : Sql.False();
        SqlNode node = new PredicateNode(PredicateOperation.InFields, items.ToImmutable(), PatternQuantifier.One, null);
        return new(negated ? SqlSemanticBuilder.Not(node) : node, captures);
    }

    /// <summary>Tests two temporal periods or two pairs of orderable endpoints for overlap.</summary>
    public static Condition Overlaps<TStart,TEnd>(this RowExpression<TStart,TEnd> left, RowExpression<TStart,TEnd> right)
        => RowOverlap(left.Node, left.Captured, right.Node, right.Captured);

    internal static Condition RowOverlap(RowValueNode left, ParameterValues leftParameters, RowValueNode right, ParameterValues rightParameters)
    {
        SqlSemanticBuilder.CheckedRowComparison(ComparisonKind.Eq, left, right);
        var start = left.Types[0];
        var end = left.Types[1];
        SqlSemanticBuilder.RequireOrderable(start);
        if (start.Id != end.Id && !(start.Id.Value is "date" or "time" or "timestamp" or "timestamptz" && end.Id.Value == "interval"))
            throw SqlSemanticBuilder.UnsupportedType("Overlaps.End");
        return new(new PredicateNode(PredicateOperation.Overlaps, [left, right], PatternQuantifier.One, null),
            ParameterValues.MergeCaptured(leftParameters, rightParameters));
    }
}
