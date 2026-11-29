namespace Korda.Orm;

public static partial class ExtendedRelationalOperations
{
    /// <summary>Compares the single SQL value returned by each query, including the empty-result NULL.</summary>
    public static Condition Compare<T>(this Query<T> left, ComparisonKind operation, Query<T> right)
    {
        var first = ScalarOperand(left);
        var second = ScalarOperand(right);
        if (!Enum.IsDefined(operation)) throw SqlSemanticBuilder.UnsupportedType("Compare.Operator");
        if (first.ConversionId != second.ConversionId) throw SqlSemanticBuilder.TypeMismatch("Compare.Subquery.ConversionId");
        return new(SqlSemanticBuilder.CheckedCompare(operation, first, first.ResultType, second, second.ResultType),
            ParameterValues.MergeCaptured(left.Captured, right.Captured));
    }

    /// <summary>Compares a scalar SELECT result with each candidate produced by ANY or ALL.</summary>
    public static Condition Compare<T>(this Query<T> left, ComparisonKind operation, QuantifiedQuery<T> right)
    {
        ArgumentNullException.ThrowIfNull(right);
        var scalar = ScalarOperand(left);
        var query = right.Query;
        var comparison = SqlSemanticBuilder.QuantifiedSubquery(operation, scalar, [scalar.ResultType],
            [scalar.ConversionId], right.Quantifier, query.Node, query.Projection.Shape);
        return new(comparison, ParameterValues.MergeCaptured(left.Captured, query.Captured));
    }

    /// <summary>Compares the projected singleton query to a supplied SQL field.</summary>
    public static Condition Compare<T>(this Query<T> left, ComparisonKind operation, Field<T> right)
    {
        ArgumentNullException.ThrowIfNull(right);
        var scalar = ScalarOperand(left);
        if (!Enum.IsDefined(operation)) throw SqlSemanticBuilder.UnsupportedType("Compare.Operator");
        SqlSemanticBuilder.RequireMatch(scalar.ResultType, right.TypeDescriptor, "Compare.Field", allowNullablePair: true);
        if (scalar.ConversionId != SqlSemanticBuilder.EffectiveConversion(right.Node))
            throw SqlSemanticBuilder.TypeMismatch("Compare.Field.ConversionId");
        if (operation is ComparisonKind.Gt or ComparisonKind.Ge or ComparisonKind.Lt or ComparisonKind.Le)
            SqlSemanticBuilder.RequireOrderable(scalar.ResultType);
        return new(SqlSemanticBuilder.Compare(operation, scalar, right.Node), ParameterValues.MergeCaptured(left.Captured, right.Captured));
    }

    private static ScalarSubqueryNode ScalarOperand<T>(Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var shape = query.Projection.Shape;
        SqlSemanticBuilder.RequireFlat(shape, 1);
        if (query.Projection.Fields is not [Field<T>]) throw SqlSemanticBuilder.TypeMismatch("Compare.Subquery.Carrier");
        var column = shape.Columns[0];
        return SqlSemanticBuilder.ScalarSubquery(query.Node, FieldOperations.NullableSubqueryType<T>(column.Type), column.ConversionId);
    }
}
