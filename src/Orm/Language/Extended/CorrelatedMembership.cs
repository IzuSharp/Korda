// Source: jOOQ 3.21.10 SelectImpl.compare/in/notIn and its degree-one Record adaptation.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class ExtendedRelationalOperations
{
    /// <summary>Compares a scalar query result with its projected carrier, captured at the call site.</summary>
    public static Condition Compare<T>(this Query<T> left, ComparisonKind comparison, T value) =>
        left.Compare(comparison, ExpressionOperand.Capture(value, ScalarDeclaration(left).Type));

    /// <summary>Checks a result record's degree and carrier before capturing its scalar cell.</summary>
    public static Condition Compare<T>(this Query<T> left, ComparisonKind comparison, DynamicRecord record)
    {
        var field = RecordOperand(left, record);
        if (!Enum.IsDefined(comparison)) throw SqlSemanticBuilder.UnsupportedType("Compare.Operator");
        var scalar = ScalarOperand(left);
        if (comparison is ComparisonKind.Gt or ComparisonKind.Ge or ComparisonKind.Lt or ComparisonKind.Le)
            SqlSemanticBuilder.RequireOrderable(scalar.ResultType);
        return new(SqlSemanticBuilder.Compare(comparison, scalar, field.Node), ParameterValues.MergeCaptured(left.Captured, field.Captured));
    }

    /// <summary>Tests the nullable result of a scalar query for membership in another one-column query.</summary>
    public static Condition In<T>(this Query<T> left, Query<T> right) => QueryMembership(left, right, false);

    /// <summary>Tests non-membership, including the SQL UNKNOWN result when a candidate is NULL.</summary>
    public static Condition NotIn<T>(this Query<T> left, Query<T> right) => QueryMembership(left, right, true);

    /// <summary>Tests a scalar query against the snapshotted cells of degree-one records.</summary>
    public static Condition In<T>(this Query<T> left, params DynamicRecord[] records) => RecordMembership(left, records, false);

    /// <summary>Tests a scalar query for non-membership in the supplied degree-one records.</summary>
    public static Condition NotIn<T>(this Query<T> left, params DynamicRecord[] records) => RecordMembership(left, records, true);

    private static Condition QueryMembership<T>(Query<T> left, Query<T> right, bool negated)
    {
        var scalar = ScalarOperand(left);
        var field = ScalarDeclaration(right);
        SqlSemanticBuilder.RequireMatch(scalar.ResultType, field.TypeDescriptor, "Subquery.In", allowNullablePair: true);
        if (scalar.ConversionId != right.Projection.Shape.Columns[0].ConversionId)
            throw SqlSemanticBuilder.TypeMismatch("Subquery.In.ConversionId");
        return new(SqlSemanticBuilder.InSubquery(scalar, right.Node, negated), ParameterValues.MergeCaptured(left.Captured, right.Captured));
    }

    private static Condition RecordMembership<T>(Query<T> query, DynamicRecord[] records, bool negated)
    {
        ArgumentNullException.ThrowIfNull(records);
        var scalar = ScalarOperand(query);
        if (records.Length == 0) return negated ? Sql.True() : Sql.False();
        var operands = ImmutableArray.CreateBuilder<SqlNode>(records.Length + 1);
        operands.Add(scalar);
        var captures = query.Captured;
        foreach (var record in records)
        {
            var field = RecordOperand(query, record);
            operands.Add(field.Node);
            captures = ParameterValues.MergeCaptured(captures, field.Captured);
        }
        var predicate = new PredicateNode(PredicateOperation.InFields, operands.MoveToImmutable(), PatternQuantifier.One, null);
        return new(negated ? SqlSemanticBuilder.Not(predicate) : predicate, captures);
    }

    private static Field<T> ScalarDeclaration<T>(Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        SqlSemanticBuilder.RequireFlat(query.Projection.Shape, 1);
        return query.Projection.Fields is [Field<T> field] ? field : throw SqlSemanticBuilder.TypeMismatch("Compare.Subquery.Carrier");
    }

    internal static Field<T> RecordOperand<T>(Query<T> query, DynamicRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var field = ScalarDeclaration(query);
        SqlSemanticBuilder.RequireFlat(record.Shape, 1);
        if (query.Projection.Shape.Columns[0].ConversionId != record.Shape.Columns[0].ConversionId)
            throw SqlSemanticBuilder.TypeMismatch("Compare.Record.ConversionId");
        return Sql.Value(record.Get(0, field.Type), field.Type);
    }
}
