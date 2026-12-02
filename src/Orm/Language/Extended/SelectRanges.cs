// The corresponding jOOQ 3.21.10 SelectImpl convenience methods are stubs.
// Korda adapts the scalar SQL predicates to a checked, degree-one SELECT.
namespace Korda.Orm;

/// <summary>A scalar SELECT range awaiting its upper endpoint.</summary>
public sealed class SelectBetweenStep<T>
{
    private readonly Query<T> source;
    internal Query<T> Source => source;
    private readonly (SqlNode Node, ParameterValues Captured) lower;
    private readonly bool symmetric;
    private readonly bool negated;

    internal SelectBetweenStep(Query<T> source, (SqlNode, ParameterValues) lower, bool symmetric, bool negated)
    {
        this.source = source;
        this.lower = lower;
        this.symmetric = symmetric;
        this.negated = negated;
        SqlSemanticBuilder.RequireOrderable(source.Projection.Shape.Columns[0].Type);
    }

    /// <summary>Completes the range with the scalar result of a second query.</summary>
    public Condition And(Query<T> upper) => Finish(ExtendedRelationalOperations.Endpoint(source, upper));

    /// <summary>Completes the range with a checked record cell.</summary>
    public Condition And(DynamicRecord upper) => Finish(ExtendedRelationalOperations.RecordEndpoint(source, upper));

    /// <summary>Completes the range with a typed expression.</summary>
    public Condition And(Field<T> upper) => Finish(ExtendedRelationalOperations.Endpoint(source, upper));

    /// <summary>Captures the upper endpoint using the projected carrier.</summary>
    public Condition And(T upper) => Finish(ExtendedRelationalOperations.ValueEndpoint(source, upper));

    private Condition Finish((SqlNode Node, ParameterValues Captured) upper)
    {
        var value = ExtendedRelationalOperations.ScalarOperand(source);
        var captured = ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(source.Captured, lower.Captured), upper.Captured);
        if (!symmetric) return new(SqlSemanticBuilder.Between(value, lower.Node, upper.Node, negated), captured);
        var predicate = new PredicateNode(PredicateOperation.BetweenSymmetric, [value, lower.Node, upper.Node], PatternQuantifier.One, null);
        return new(negated ? SqlSemanticBuilder.Not(predicate) : predicate, captured);
    }
}

public static partial class ExtendedRelationalOperations
{
    /// <summary>Starts the Between predicate with a captured value as its lower endpoint.</summary>
    public static SelectBetweenStep<T> Between<T>(this Query<T> left, T lower) =>
        new(left, ValueEndpoint(left, lower), false, false);

    /// <summary>Completes the Between predicate with two checked endpoints.</summary>
    public static Condition Between<T>(this Query<T> left, T lower, T upper) =>
        left.Between(lower).And(upper);

    /// <summary>Starts the Between predicate with a degree-one record as its lower endpoint.</summary>
    public static SelectBetweenStep<T> Between<T>(this Query<T> left, DynamicRecord lower) =>
        new(left, RecordEndpoint(left, lower), false, false);

    /// <summary>Completes the Between predicate with two checked endpoints.</summary>
    public static Condition Between<T>(this Query<T> left, DynamicRecord lower, DynamicRecord upper) =>
        left.Between(lower).And(upper);

    /// <summary>Starts the Between predicate with a scalar query as its lower endpoint.</summary>
    public static SelectBetweenStep<T> Between<T>(this Query<T> left, Query<T> lower) =>
        new(left, Endpoint(left, lower), false, false);

    /// <summary>Completes the Between predicate with two checked endpoints.</summary>
    public static Condition Between<T>(this Query<T> left, Query<T> lower, Query<T> upper) =>
        left.Between(lower).And(upper);

    /// <summary>Starts the Between predicate with a typed expression as its lower endpoint.</summary>
    public static SelectBetweenStep<T> Between<T>(this Query<T> left, Field<T> lower) =>
        new(left, Endpoint(left, lower), false, false);

    /// <summary>Completes the Between predicate with two checked endpoints.</summary>
    public static Condition Between<T>(this Query<T> left, Field<T> lower, Field<T> upper) =>
        left.Between(lower).And(upper);

    /// <summary>Starts the BetweenSymmetric predicate with a captured value as its lower endpoint.</summary>
    public static SelectBetweenStep<T> BetweenSymmetric<T>(this Query<T> left, T lower) =>
        new(left, ValueEndpoint(left, lower), true, false);

    /// <summary>Completes the BetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition BetweenSymmetric<T>(this Query<T> left, T lower, T upper) =>
        left.BetweenSymmetric(lower).And(upper);

    /// <summary>Starts the BetweenSymmetric predicate with a degree-one record as its lower endpoint.</summary>
    public static SelectBetweenStep<T> BetweenSymmetric<T>(this Query<T> left, DynamicRecord lower) =>
        new(left, RecordEndpoint(left, lower), true, false);

    /// <summary>Completes the BetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition BetweenSymmetric<T>(this Query<T> left, DynamicRecord lower, DynamicRecord upper) =>
        left.BetweenSymmetric(lower).And(upper);

    /// <summary>Starts the BetweenSymmetric predicate with a scalar query as its lower endpoint.</summary>
    public static SelectBetweenStep<T> BetweenSymmetric<T>(this Query<T> left, Query<T> lower) =>
        new(left, Endpoint(left, lower), true, false);

    /// <summary>Completes the BetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition BetweenSymmetric<T>(this Query<T> left, Query<T> lower, Query<T> upper) =>
        left.BetweenSymmetric(lower).And(upper);

    /// <summary>Starts the BetweenSymmetric predicate with a typed expression as its lower endpoint.</summary>
    public static SelectBetweenStep<T> BetweenSymmetric<T>(this Query<T> left, Field<T> lower) =>
        new(left, Endpoint(left, lower), true, false);

    /// <summary>Completes the BetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition BetweenSymmetric<T>(this Query<T> left, Field<T> lower, Field<T> upper) =>
        left.BetweenSymmetric(lower).And(upper);

    /// <summary>Starts the NotBetween predicate with a captured value as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetween<T>(this Query<T> left, T lower) =>
        new(left, ValueEndpoint(left, lower), false, true);

    /// <summary>Completes the NotBetween predicate with two checked endpoints.</summary>
    public static Condition NotBetween<T>(this Query<T> left, T lower, T upper) =>
        left.NotBetween(lower).And(upper);

    /// <summary>Starts the NotBetween predicate with a degree-one record as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetween<T>(this Query<T> left, DynamicRecord lower) =>
        new(left, RecordEndpoint(left, lower), false, true);

    /// <summary>Completes the NotBetween predicate with two checked endpoints.</summary>
    public static Condition NotBetween<T>(this Query<T> left, DynamicRecord lower, DynamicRecord upper) =>
        left.NotBetween(lower).And(upper);

    /// <summary>Starts the NotBetween predicate with a scalar query as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetween<T>(this Query<T> left, Query<T> lower) =>
        new(left, Endpoint(left, lower), false, true);

    /// <summary>Completes the NotBetween predicate with two checked endpoints.</summary>
    public static Condition NotBetween<T>(this Query<T> left, Query<T> lower, Query<T> upper) =>
        left.NotBetween(lower).And(upper);

    /// <summary>Starts the NotBetween predicate with a typed expression as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetween<T>(this Query<T> left, Field<T> lower) =>
        new(left, Endpoint(left, lower), false, true);

    /// <summary>Completes the NotBetween predicate with two checked endpoints.</summary>
    public static Condition NotBetween<T>(this Query<T> left, Field<T> lower, Field<T> upper) =>
        left.NotBetween(lower).And(upper);

    /// <summary>Starts the NotBetweenSymmetric predicate with a captured value as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetweenSymmetric<T>(this Query<T> left, T lower) =>
        new(left, ValueEndpoint(left, lower), true, true);

    /// <summary>Completes the NotBetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition NotBetweenSymmetric<T>(this Query<T> left, T lower, T upper) =>
        left.NotBetweenSymmetric(lower).And(upper);

    /// <summary>Starts the NotBetweenSymmetric predicate with a degree-one record as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetweenSymmetric<T>(this Query<T> left, DynamicRecord lower) =>
        new(left, RecordEndpoint(left, lower), true, true);

    /// <summary>Completes the NotBetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition NotBetweenSymmetric<T>(this Query<T> left, DynamicRecord lower, DynamicRecord upper) =>
        left.NotBetweenSymmetric(lower).And(upper);

    /// <summary>Starts the NotBetweenSymmetric predicate with a scalar query as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetweenSymmetric<T>(this Query<T> left, Query<T> lower) =>
        new(left, Endpoint(left, lower), true, true);

    /// <summary>Completes the NotBetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition NotBetweenSymmetric<T>(this Query<T> left, Query<T> lower, Query<T> upper) =>
        left.NotBetweenSymmetric(lower).And(upper);

    /// <summary>Starts the NotBetweenSymmetric predicate with a typed expression as its lower endpoint.</summary>
    public static SelectBetweenStep<T> NotBetweenSymmetric<T>(this Query<T> left, Field<T> lower) =>
        new(left, Endpoint(left, lower), true, true);

    /// <summary>Completes the NotBetweenSymmetric predicate with two checked endpoints.</summary>
    public static Condition NotBetweenSymmetric<T>(this Query<T> left, Field<T> lower, Field<T> upper) =>
        left.NotBetweenSymmetric(lower).And(upper);

    /// <summary>Tests null-safe inequality against a second scalar query.</summary>
    public static Condition IsDistinctFrom<T>(this Query<T> left, Query<T> right) =>
        left.Compare(ComparisonKind.IsDistinctFrom, right);

    /// <summary>Tests null-safe inequality against a degree-one record.</summary>
    public static Condition IsDistinctFrom<T>(this Query<T> left, DynamicRecord right) =>
        left.Compare(ComparisonKind.IsDistinctFrom, right);

    /// <summary>Tests null-safe inequality against a captured value.</summary>
    public static Condition IsDistinctFrom<T>(this Query<T> left, T right) =>
        left.Compare(ComparisonKind.IsDistinctFrom, right);

    /// <summary>Tests null-safe inequality against a quantified result.</summary>
    public static Condition IsDistinctFrom<T>(this Query<T> left, QuantifiedQuery<T> right) =>
        left.Compare(ComparisonKind.IsDistinctFrom, right);

    /// <summary>Tests null-safe equality against a second scalar query.</summary>
    public static Condition IsNotDistinctFrom<T>(this Query<T> left, Query<T> right) =>
        left.Compare(ComparisonKind.IsNotDistinctFrom, right);

    /// <summary>Tests null-safe equality against a degree-one record.</summary>
    public static Condition IsNotDistinctFrom<T>(this Query<T> left, DynamicRecord right) =>
        left.Compare(ComparisonKind.IsNotDistinctFrom, right);

    /// <summary>Tests null-safe equality against a captured value.</summary>
    public static Condition IsNotDistinctFrom<T>(this Query<T> left, T right) =>
        left.Compare(ComparisonKind.IsNotDistinctFrom, right);

    /// <summary>Tests null-safe equality against a quantified result.</summary>
    public static Condition IsNotDistinctFrom<T>(this Query<T> left, QuantifiedQuery<T> right) =>
        left.Compare(ComparisonKind.IsNotDistinctFrom, right);

    internal static (SqlNode, ParameterValues) RecordEndpoint<T>(Query<T> left, DynamicRecord record)
    {
        var field = RecordOperand(left, record);
        return (field.Node, field.Captured);
    }

    internal static (SqlNode, ParameterValues) ValueEndpoint<T>(Query<T> left, T value) =>
        Endpoint(left, ExpressionOperand.Capture(value, ScalarDeclaration(left).Type));

    internal static (SqlNode, ParameterValues) Endpoint<T>(Query<T> left, Field<T> endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        CheckEndpoint(left, endpoint.TypeDescriptor, SqlSemanticBuilder.EffectiveConversion(endpoint.Node));
        return (endpoint.Node, endpoint.Captured);
    }

    internal static (SqlNode, ParameterValues) Endpoint<T>(Query<T> left, Query<T> endpoint)
    {
        var scalar = ScalarOperand(endpoint);
        CheckEndpoint(left, scalar.ResultType, scalar.ConversionId);
        return (scalar, endpoint.Captured);
    }

    private static void CheckEndpoint<T>(Query<T> left, SqlTypeDescriptor type, string? conversion)
    {
        var subject = ScalarOperand(left);
        SqlSemanticBuilder.RequireMatch(subject.ResultType, type, "Select.Between.Endpoint", allowNullablePair: true);
        if (subject.ConversionId != conversion) throw SqlSemanticBuilder.TypeMismatch("Select.Between.Endpoint.ConversionId");
    }
}
