namespace Korda.Orm;

// AbstractField.compare at jOOQ 3c58109e accepts different operators for scalar and quantified inputs.
public static partial class FieldOperations
{
    /// <summary>Applies a comparison grammar token to one frozen scalar value.</summary>
    public static Condition CompareWith<T>(this Field<T> left, SqlComparator comparator, T value) =>
        left.CompareWith(comparator, ExpressionOperand.Capture(value, left.Type));

    /// <summary>Applies a comparison grammar token to a compatible scalar expression.</summary>
    public static Condition CompareWith<T>(this Field<T> left, SqlComparator comparator, Field<T> right)
    {
        if (ComparisonOf(comparator) is { } ordinary) return left.Compare(ordinary, right);
        if (comparator is SqlComparator.In or SqlComparator.NotIn)
        {
            if (right.Node is not ScalarSubqueryNode subquery) throw InvalidComparator(comparator);
            SqlSemanticBuilder.RequireMatch(left.TypeDescriptor, right.TypeDescriptor, "Compare.In", allowNullablePair: true);
            SqlSemanticBuilder.SameConversion(left.Node, right.Node, "Compare.In.ConversionId");
            return new(SqlSemanticBuilder.InSubquery(left.Node, subquery.Query, comparator == SqlComparator.NotIn),
                ParameterValues.MergeCaptured(left.Captured, right.Captured));
        }
        var op = PatternOf(comparator, false);
        SqlSemanticBuilder.SameConversion(left.Node, right.Node, "Compare.Pattern.ConversionId");
        var pattern = PatternPredicates.Pattern(left, right, op);
        return comparator == SqlComparator.NotLikeIgnoreCase ? pattern.Not() : pattern;
    }

    /// <summary>Uses a subquery for membership, or its single scalar result for ordinary and pattern comparisons.</summary>
    public static Condition CompareWith<T>(this Field<T> left, SqlComparator comparator, Query<T> right)
    {
        if (ComparisonOf(comparator) is { } ordinary) return left.Compare(ordinary, right);
        SqlSemanticBuilder.RequireFlat(right.Projection.Shape, 1);
        var column = right.Projection.Shape.Columns[0];
        SqlSemanticBuilder.RequireMatch(left.TypeDescriptor, column.Type, "Compare.Query", allowNullablePair: true);
        if (SqlSemanticBuilder.EffectiveConversion(left.Node) != column.ConversionId)
            throw SqlSemanticBuilder.TypeMismatch("Compare.Query.ConversionId");
        if (comparator is SqlComparator.In or SqlComparator.NotIn)
            return new(SqlSemanticBuilder.InSubquery(left.Node, right.Node, comparator == SqlComparator.NotIn),
                ParameterValues.MergeCaptured(left.Captured, right.Captured));
        AtomSemantics.RequirePatternType(left.TypeDescriptor, PatternOf(comparator, false));
        var nullable = SqlTypes.Define<T>(column.Type with { Nullability = SqlNullability.Nullable });
        var field = new Field<T>(nullable, SqlSemanticBuilder.ScalarSubquery(right.Node, nullable.Descriptor, column.ConversionId), right.Captured);
        return left.CompareWith(comparator, field);
    }

    /// <summary>Compares a scalar to the rows in ANY or ALL with the declared quantified comparator.</summary>
    public static Condition CompareWith<T>(this Field<T> left, SqlComparator comparator, QuantifiedQuery<T> right)
    {
        if (ComparisonOf(comparator) is { } ordinary) return left.Compare(ordinary, right);
        return PatternPredicates.Quantified(left, right, PatternOf(comparator, true));
    }

    /// <summary>Compares a scalar to each element of a typed quantified array.</summary>
    public static Condition CompareWith<T>(this Field<T> left, SqlComparator comparator, QuantifiedArray<T> right)
    {
        if (ComparisonOf(comparator) is { } ordinary)
        {
            if (ordinary is ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom) throw InvalidComparator(comparator);
            return ExtendedRowOperations.ArrayComparison(left, right, ordinary);
        }
        var op = PatternOf(comparator, true);
        AtomSemantics.RequirePatternType(left.TypeDescriptor, op);
        SqlSemanticBuilder.RequireMatch(left.TypeDescriptor, right.Element.Descriptor, "Compare.Array.Element", allowNullablePair: true);
        if (SqlSemanticBuilder.EffectiveConversion(left.Node) is not null) throw SqlSemanticBuilder.TypeMismatch("Compare.Array.ConversionId");
        return new(new PredicateNode(op, [left.Node, right.Array.Node], right.Quantifier == Quantifier.Any ? PatternQuantifier.Any : PatternQuantifier.All, null),
            ParameterValues.MergeCaptured(left.Captured, right.Array.Captured));
    }

    private static ComparisonKind? ComparisonOf(SqlComparator comparator) => comparator switch
    {
        SqlComparator.Equal => ComparisonKind.Eq, SqlComparator.NotEqual => ComparisonKind.Ne,
        SqlComparator.Greater => ComparisonKind.Gt, SqlComparator.GreaterOrEqual => ComparisonKind.Ge,
        SqlComparator.Less => ComparisonKind.Lt, SqlComparator.LessOrEqual => ComparisonKind.Le,
        SqlComparator.IsDistinctFrom => ComparisonKind.IsDistinctFrom, SqlComparator.IsNotDistinctFrom => ComparisonKind.IsNotDistinctFrom,
        _ => null
    };

    private static PredicateOperation PatternOf(SqlComparator comparator, bool quantified) => comparator switch
    {
        SqlComparator.Like => PredicateOperation.Like, SqlComparator.NotLike => PredicateOperation.NotLike,
        SqlComparator.SimilarTo => PredicateOperation.Similar, SqlComparator.NotSimilarTo => PredicateOperation.NotSimilar,
        SqlComparator.LikeIgnoreCase or SqlComparator.NotLikeIgnoreCase when !quantified => PredicateOperation.LikeIgnoreCase,
        _ => throw InvalidComparator(comparator)
    };

    private static KordaOrmException InvalidComparator(SqlComparator comparator) =>
        new("KORM-QUERY-002", "Compare", $"The SQL comparator {comparator} is unavailable for the supplied operand form.");
}
