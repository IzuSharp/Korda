using System.Collections.Immutable;
namespace Korda.Orm;

/// <summary>SQL comparison operations for typed scalar fields.</summary>
public static partial class FieldOperations
{
    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition Eq<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.Eq, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition Ne<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.Ne, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition Lt<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.Lt, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition Le<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.Le, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition Gt<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.Gt, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition Ge<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.Ge, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition IsDistinctFrom<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.IsDistinctFrom, query);

    /// <summary>Compares one scalar field with a scalar subquery, using SQL NULL on an empty result.</summary>
    public static Condition IsNotDistinctFrom<T>(this Field<T> field, Query<T> query) =>
        Compare(field, ComparisonKind.IsNotDistinctFrom, query);
}

public static partial class FieldOperations
{
    /// <summary>Uses the declared ordinary or null-safe SQL comparison operator.</summary>
    public static Condition Compare<T>(this Field<T> left, ComparisonKind operation, Field<T> right)
    {
        if (!Enum.IsDefined(operation)) throw SqlSemanticBuilder.UnsupportedType("Compare.Operator");
        return Comparison(left, right, operation);
    }

    /// <summary>Captures a scalar operand for the declared comparison operator.</summary>
    public static Condition Compare<T>(this Field<T> left, ComparisonKind operation, T value) =>
        Compare(left, operation, ExpressionOperand.Capture(value, left.Type));

    /// <summary>Applies the declared operator to a scalar subquery with one compatible projection.</summary>
    public static Condition Compare<T>(this Field<T> left, ComparisonKind operation, Query<T> query)
    {
        if (!Enum.IsDefined(operation)) throw SqlSemanticBuilder.UnsupportedType("Compare.Operator");
        SqlSemanticBuilder.RequireFlat(query.Projection.Shape, 1);
        var column = query.Projection.Shape.Columns[0];
        SqlSemanticBuilder.RequireMatch(left.TypeDescriptor, column.Type, "Compare.Subquery", allowNullablePair: true);
        if (SqlSemanticBuilder.EffectiveConversion(left.Node) != column.ConversionId)
            throw SqlSemanticBuilder.TypeMismatch("Compare.Subquery.ConversionId");
        if (operation is ComparisonKind.Gt or ComparisonKind.Ge or ComparisonKind.Lt or ComparisonKind.Le)
            SqlSemanticBuilder.RequireOrderable(left.TypeDescriptor);
        var type = NullableSubqueryType<T>(column.Type);
        return new(SqlSemanticBuilder.Compare(operation, left.Node, SqlSemanticBuilder.ScalarSubquery(query.Node, type, column.ConversionId)),
            ParameterValues.MergeCaptured(left.Captured, query.Captured));
    }

    internal static SqlTypeDescriptor NullableSubqueryType<T>(SqlTypeDescriptor source) => NullableSubqueryType(source, typeof(T).IsValueType);

    internal static SqlTypeDescriptor NullableSubqueryType(SqlTypeDescriptor source, bool valueType)
    {
        if (source.Nullability == SqlNullability.Nullable) return source;
        if (!valueType) return source with { Nullability = SqlNullability.Nullable };
        var nullable = source.Id.Value switch
        {
            "int8" => SqlTypes.NullableInt8.Descriptor, "uint8" => SqlTypes.NullableUInt8.Descriptor,
            "uint16" => SqlTypes.NullableUInt16.Descriptor, "uint32" => SqlTypes.NullableUInt32.Descriptor,
            "decimal-integer" => SqlTypes.NullableDecimalInteger.Descriptor, "timetz" => SqlTypes.NullableOffsetTime.Descriptor,
            "interval-day-second" => SqlTypes.NullableDayToSecond.Descriptor,
            "int16" => SqlTypes.NullableInt16.Descriptor, "int32" => SqlTypes.NullableInt32.Descriptor,
            "int64" => SqlTypes.NullableInt64.Descriptor, "uint64" => SqlTypes.NullableUInt64.Descriptor,
            "float32" => SqlTypes.NullableFloat32.Descriptor, "float64" => SqlTypes.NullableFloat64.Descriptor,
            "decimal" => SqlTypes.NullableDecimal.Descriptor, "boolean" => SqlTypes.NullableBoolean.Descriptor,
            "uuid" => SqlTypes.NullableUuid.Descriptor, "date" => SqlTypes.NullableDate.Descriptor,
            "time" => SqlTypes.NullableTime.Descriptor, "timestamp" => SqlTypes.NullableTimestamp.Descriptor,
            "timestamptz" => SqlTypes.NullableTimestampTz.Descriptor,
            _ => throw SqlSemanticBuilder.UnsupportedType("Compare.Subquery.NullableCarrier")
        };
        SqlSemanticBuilder.RequireMatch(source, nullable with { Facets = source.Facets }, "Compare.Subquery.Carrier", allowNullablePair: true);
        return nullable with { Facets = source.Facets };
    }

    /// <summary>Tests SQL membership against fixed field expressions.</summary>
    public static Condition In<T>(this Field<T> field, params Field<T>[] values) => FieldList(field, values, false);

    /// <summary>Tests SQL non-membership against fixed field expressions, preserving UNKNOWN.</summary>
    public static Condition NotIn<T>(this Field<T> field, params Field<T>[] values) => FieldList(field, values, true);

    private static Condition FieldList<T>(Field<T> field, Field<T>[] values, bool negated)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 0) return negated ? Sql.True() : Sql.False();
        var arguments = ImmutableArray.CreateBuilder<SqlNode>(values.Length + 1);
        arguments.Add(field.Node);
        var captures = field.Captured;
        foreach (var item in values)
        {
            SqlSemanticBuilder.RequireMatch(field.TypeDescriptor, item.TypeDescriptor, "In.Field", allowNullablePair: true);
            SqlSemanticBuilder.SameConversion(field.Node, item.Node, "In.Field.ConversionId");
            arguments.Add(item.Node);
            captures = ParameterValues.MergeCaptured(captures, item.Captured);
        }
        var node = new PredicateNode(PredicateOperation.InFields, arguments.MoveToImmutable(), PatternQuantifier.One, null);
        return new(negated ? SqlSemanticBuilder.Not(node) : node, captures);
    }
}
