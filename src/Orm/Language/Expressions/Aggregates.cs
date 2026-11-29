// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// Count, Sum, Min, Max, Avg. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Counts all input rows.</summary>
    public static Field<long> Count() =>
        new(SqlTypes.Int64, SqlSemanticBuilder.Function(FunctionId.Count, [], SqlTypes.Int64.Descriptor, null, false), ParameterValues.Empty);

    /// <summary>Counts non-NULL input values.</summary>
    public static Field<long> Count<T>(Field<T> value) =>
        Aggregate(value, SqlTypes.Int64, FunctionId.Count, null, false);

    /// <summary>Counts non-NULL input values after duplicate elimination.</summary>
    public static Field<long> CountDistinct<T>(Field<T> value) =>
        Aggregate(value, SqlTypes.Int64, FunctionId.Count, null, true);

    /// <summary>Returns the nullable minimum input value.</summary>
    public static Field<T?> Min<T>(Field<T> value) where T : struct =>
        OrderedAggregate(value, SqlTypes.Nullable(value.Type), FunctionId.Min);

    /// <summary>Returns the nullable minimum input value.</summary>
    public static Field<T?> Min<T>(Field<T?> value) where T : struct =>
        OrderedAggregate(value, value.Type, FunctionId.Min);

    /// <summary>Aggregates a registered orderable reference type.</summary>
    public static Field<T?> MinReference<T>(Field<T> value) where T : class? =>
        OrderedAggregate(value, ReferenceResult(value.Type), FunctionId.Min);

    /// <summary>Returns the nullable maximum input value.</summary>
    public static Field<T?> Max<T>(Field<T> value) where T : struct =>
        OrderedAggregate(value, SqlTypes.Nullable(value.Type), FunctionId.Max);

    /// <summary>Returns the nullable maximum input value.</summary>
    public static Field<T?> Max<T>(Field<T?> value) where T : struct =>
        OrderedAggregate(value, value.Type, FunctionId.Max);

    /// <summary>Aggregates a registered orderable reference type.</summary>
    public static Field<T?> MaxReference<T>(Field<T> value) where T : class? =>
        OrderedAggregate(value, ReferenceResult(value.Type), FunctionId.Max);

    /// <summary>Returns a nullable decimal using SQL SUM over int16.</summary>
    public static Field<decimal?> Sum(Field<short> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "int16", "aggregate.int-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over int16.</summary>
    public static Field<decimal?> Sum(Field<short?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "int16", "aggregate.int-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over int16.</summary>
    public static Field<decimal?> Avg(Field<short> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "int16", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over int16.</summary>
    public static Field<decimal?> Avg(Field<short?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "int16", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over int32.</summary>
    public static Field<decimal?> Sum(Field<int> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "int32", "aggregate.int-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over int32.</summary>
    public static Field<decimal?> Sum(Field<int?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "int32", "aggregate.int-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over int32.</summary>
    public static Field<decimal?> Avg(Field<int> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "int32", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over int32.</summary>
    public static Field<decimal?> Avg(Field<int?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "int32", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over int64.</summary>
    public static Field<decimal?> Sum(Field<long> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "int64", "aggregate.int-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over int64.</summary>
    public static Field<decimal?> Sum(Field<long?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "int64", "aggregate.int-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over int64.</summary>
    public static Field<decimal?> Avg(Field<long> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "int64", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over int64.</summary>
    public static Field<decimal?> Avg(Field<long?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "int64", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over decimal.</summary>
    public static Field<decimal?> Sum(Field<decimal> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "decimal", "aggregate.decimal-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL SUM over decimal.</summary>
    public static Field<decimal?> Sum(Field<decimal?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Sum, "decimal", "aggregate.decimal-sum.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over decimal.</summary>
    public static Field<decimal?> Avg(Field<decimal> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "decimal", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable decimal using SQL AVG over decimal.</summary>
    public static Field<decimal?> Avg(Field<decimal?> value) =>
        NumericAggregate(value, SqlTypes.NullableDecimal, FunctionId.Avg, "decimal", "aggregate.numeric-avg.decimal");

    /// <summary>Returns a nullable double using SQL SUM over float32.</summary>
    public static Field<double?> Sum(Field<float> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Sum, "float32", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL SUM over float32.</summary>
    public static Field<double?> Sum(Field<float?> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Sum, "float32", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL AVG over float32.</summary>
    public static Field<double?> Avg(Field<float> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Avg, "float32", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL AVG over float32.</summary>
    public static Field<double?> Avg(Field<float?> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Avg, "float32", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL SUM over float64.</summary>
    public static Field<double?> Sum(Field<double> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Sum, "float64", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL SUM over float64.</summary>
    public static Field<double?> Sum(Field<double?> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Sum, "float64", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL AVG over float64.</summary>
    public static Field<double?> Avg(Field<double> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Avg, "float64", "aggregate.floating.double");

    /// <summary>Returns a nullable double using SQL AVG over float64.</summary>
    public static Field<double?> Avg(Field<double?> value) =>
        NumericAggregate(value, SqlTypes.NullableFloat64, FunctionId.Avg, "float64", "aggregate.floating.double");

    internal static SqlType<T?> ReferenceResult<T>(SqlType<T> type) where T : class? =>
        new(type.Descriptor with { Nullability = SqlNullability.Nullable },
            type.Snapshot is { } copy ? value => value is null ? null : copy(value) : null);

    private static Field<TResult> NumericAggregate<T, TResult>(Field<T> value, SqlType<TResult> result,
        FunctionId kind, string inputId, string conversion)
    {
        if (value.TypeDescriptor.Id.Value != inputId || value.TypeDescriptor.Facets.Domain is not null)
            throw SqlSemanticBuilder.UnsupportedType("Aggregate.Type");
        return Aggregate(value, result, kind, conversion, false);
    }

    private static Field<TResult> OrderedAggregate<T, TResult>(Field<T> value, SqlType<TResult> result, FunctionId kind)
    {
        SqlSemanticBuilder.RequireOrderable(value.TypeDescriptor);
        return Aggregate(value, result, kind, SqlSemanticBuilder.EffectiveConversion(value.Node), false);
    }

    private static Field<TResult> Aggregate<T, TResult>(Field<T> value, SqlType<TResult> result,
        FunctionId kind, string? conversion, bool distinct) =>
        new(result, SqlSemanticBuilder.Function(kind, [value.Node], result.Descriptor, conversion, distinct), value.Captured);
}
