// SQL reference: jOOQ DSL aggregate factories, 3c58109e7ab69772de75e640852935ee7e284177 (Apache-2.0).
// Independent C# construction using SQL type descriptors and frozen capture sidecars.
using System.Collections.Immutable;
using System.Numerics;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Counts all rows using an Int64 result.</summary>
    public static Field<long> CountLarge() =>
        Count();

    /// <summary>Counts non-NULL input values.</summary>
    public static Field<long> CountLarge<T>(Field<T> value) =>
        AggregateField(AggregateId.Count, SqlTypes.Int64, false, null, value);

    /// <summary>Counts distinct non-NULL values.</summary>
    public static Field<long> CountLargeDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.Count, SqlTypes.Int64, true, null, value);

    /// <summary>Counts distinct non-NULL values.</summary>
    public static Field<long> ApproxCountDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.ApproxCountDistinct, SqlTypes.Int64, false, null, value);

    /// <summary>Counts distinct non-NULL values.</summary>
    public static Field<long> ApproxCountLargeDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.ApproxCountLargeDistinct, SqlTypes.Int64, false, null, value);

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<short> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<short?> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<short> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<short?> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<int> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<int?> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<int> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<int?> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<long> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<long?> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<long> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<long?> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<decimal> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<decimal?> SumDistinct(Field<decimal?> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<decimal> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<decimal?> AvgDistinct(Field<decimal?> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<double?> SumDistinct(Field<float> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<double?> SumDistinct(Field<float?> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<double?> AvgDistinct(Field<float> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<double?> AvgDistinct(Field<float?> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<double?> SumDistinct(Field<double> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the SUM result contract.</summary>
    public static Field<double?> SumDistinct(Field<double?> value) =>
        DistinctAggregate(Sum(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<double?> AvgDistinct(Field<double> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates distinct values using the AVG result contract.</summary>
    public static Field<double?> AvgDistinct(Field<double?> value) =>
        DistinctAggregate(Avg(value));

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> AnyValue<T>(Field<T> value) where T : struct =>
        OrderedValueAggregate(AggregateId.AnyValue, value, SqlTypes.Nullable(value.Type), false, false, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> AnyValue<T>(Field<T?> value) where T : struct =>
        OrderedValueAggregate(AggregateId.AnyValue, value, value.Type, false, false, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> AnyValueReference<T>(Field<T> value) where T : class? =>
        OrderedValueAggregate(AggregateId.AnyValue, value, ReferenceResult(value.Type), false, false, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> Mode<T>(Field<T> value) where T : struct =>
        OrderedValueAggregate(AggregateId.Mode, value, SqlTypes.Nullable(value.Type), false, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> Mode<T>(Field<T?> value) where T : struct =>
        OrderedValueAggregate(AggregateId.Mode, value, value.Type, false, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> ModeReference<T>(Field<T> value) where T : class? =>
        OrderedValueAggregate(AggregateId.Mode, value, ReferenceResult(value.Type), false, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MinDistinct<T>(Field<T> value) where T : struct =>
        OrderedValueAggregate(AggregateId.Min, value, SqlTypes.Nullable(value.Type), true, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MinDistinct<T>(Field<T?> value) where T : struct =>
        OrderedValueAggregate(AggregateId.Min, value, value.Type, true, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MinDistinctReference<T>(Field<T> value) where T : class? =>
        OrderedValueAggregate(AggregateId.Min, value, ReferenceResult(value.Type), true, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MaxDistinct<T>(Field<T> value) where T : struct =>
        OrderedValueAggregate(AggregateId.Max, value, SqlTypes.Nullable(value.Type), true, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MaxDistinct<T>(Field<T?> value) where T : struct =>
        OrderedValueAggregate(AggregateId.Max, value, value.Type, true, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MaxDistinctReference<T>(Field<T> value) where T : class? =>
        OrderedValueAggregate(AggregateId.Max, value, ReferenceResult(value.Type), true, true, null);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MinBy<T, TKey>(Field<T> value, Field<TKey> by) where T : struct =>
        OrderedValueAggregate(AggregateId.MinBy, value, SqlTypes.Nullable(value.Type), false, true, by);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MinBy<T, TKey>(Field<T?> value, Field<TKey> by) where T : struct =>
        OrderedValueAggregate(AggregateId.MinBy, value, value.Type, false, true, by);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MinByReference<T, TKey>(Field<T> value, Field<TKey> by) where T : class? =>
        OrderedValueAggregate(AggregateId.MinBy, value, ReferenceResult(value.Type), false, true, by);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MaxBy<T, TKey>(Field<T> value, Field<TKey> by) where T : struct =>
        OrderedValueAggregate(AggregateId.MaxBy, value, SqlTypes.Nullable(value.Type), false, true, by);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MaxBy<T, TKey>(Field<T?> value, Field<TKey> by) where T : struct =>
        OrderedValueAggregate(AggregateId.MaxBy, value, value.Type, false, true, by);

    /// <summary>Aggregates a typed input with its original nullable result representation.</summary>
    public static Field<T?> MaxByReference<T, TKey>(Field<T> value, Field<TKey> by) where T : class? =>
        OrderedValueAggregate(AggregateId.MaxBy, value, ReferenceResult(value.Type), false, true, by);

    /// <summary>Computes the SQL RegrCount aggregate over paired numeric inputs.</summary>
    public static Field<long> RegrCount<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrCount, SqlTypes.Int64, false, y, x);

    /// <summary>Computes the SQL RegrCount aggregate over paired numeric inputs.</summary>
    public static Field<long> RegrCount<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrCount, SqlTypes.Int64, false, y, x);

    /// <summary>Computes the SQL RegrCount aggregate over paired numeric inputs.</summary>
    public static Field<long> RegrCount<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrCount, SqlTypes.Int64, false, y, x);

    /// <summary>Computes the SQL RegrCount aggregate over paired numeric inputs.</summary>
    public static Field<long> RegrCount<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrCount, SqlTypes.Int64, false, y, x);

    /// <summary>Computes the SQL Corr aggregate over paired numeric inputs.</summary>
    public static Field<double?> Corr<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.Corr, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL Corr aggregate over paired numeric inputs.</summary>
    public static Field<double?> Corr<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.Corr, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL Corr aggregate over paired numeric inputs.</summary>
    public static Field<double?> Corr<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.Corr, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL Corr aggregate over paired numeric inputs.</summary>
    public static Field<double?> Corr<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.Corr, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarPop aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarPop<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarPop, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarPop aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarPop<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarPop, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarPop aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarPop<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarPop, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarPop aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarPop<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarPop, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarSamp aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarSamp<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarSamp, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarSamp aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarSamp<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarSamp, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarSamp aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarSamp<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarSamp, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL CovarSamp aggregate over paired numeric inputs.</summary>
    public static Field<double?> CovarSamp<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.CovarSamp, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgX<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgX<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgX<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgX<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgY<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgY<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgY<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrAvgY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrAvgY<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrAvgY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrIntercept aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrIntercept<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrIntercept, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrIntercept aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrIntercept<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrIntercept, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrIntercept aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrIntercept<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrIntercept, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrIntercept aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrIntercept<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrIntercept, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrR2 aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrR2<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrR2, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrR2 aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrR2<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrR2, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrR2 aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrR2<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrR2, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrR2 aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrR2<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrR2, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSlope aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSlope<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSlope, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSlope aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSlope<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSlope, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSlope aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSlope<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSlope, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSlope aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSlope<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSlope, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXX<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXX<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXX<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXX aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXX<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXX, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXY<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXY<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXY<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSXY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSXY<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSXY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSYY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSYY<TY, TX>(Field<TY> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSYY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSYY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSYY<TY, TX>(Field<TY> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSYY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSYY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSYY<TY, TX>(Field<TY?> y, Field<TX> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSYY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL RegrSYY aggregate over paired numeric inputs.</summary>
    public static Field<double?> RegrSYY<TY, TX>(Field<TY?> y, Field<TX?> x)
        where TY : struct, INumber<TY> where TX : struct, INumber<TX> =>
        NumericSetAggregate(AggregateId.RegrSYY, SqlTypes.NullableFloat64, false, y, x);

    /// <summary>Computes the SQL Median aggregate over numeric inputs.</summary>
    public static Field<double?> Median<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.Median, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL Median aggregate over numeric inputs.</summary>
    public static Field<double?> Median<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.Median, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL Product aggregate over numeric inputs.</summary>
    public static Field<decimal?> Product<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.Product, SqlTypes.NullableDecimal, false, value);

    /// <summary>Computes the SQL Product aggregate over numeric inputs.</summary>
    public static Field<decimal?> Product<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.Product, SqlTypes.NullableDecimal, false, value);

    /// <summary>Computes the SQL ProductDistinct aggregate over numeric inputs.</summary>
    public static Field<decimal?> ProductDistinct<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.Product, SqlTypes.NullableDecimal, true, value);

    /// <summary>Computes the SQL ProductDistinct aggregate over numeric inputs.</summary>
    public static Field<decimal?> ProductDistinct<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.Product, SqlTypes.NullableDecimal, true, value);

    /// <summary>Computes the SQL StddevPop aggregate over numeric inputs.</summary>
    public static Field<double?> StddevPop<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.StddevPop, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL StddevPop aggregate over numeric inputs.</summary>
    public static Field<double?> StddevPop<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.StddevPop, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL StddevSamp aggregate over numeric inputs.</summary>
    public static Field<double?> StddevSamp<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.StddevSamp, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL StddevSamp aggregate over numeric inputs.</summary>
    public static Field<double?> StddevSamp<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.StddevSamp, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL VarPop aggregate over numeric inputs.</summary>
    public static Field<double?> VarPop<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.VarPop, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL VarPop aggregate over numeric inputs.</summary>
    public static Field<double?> VarPop<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.VarPop, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL VarSamp aggregate over numeric inputs.</summary>
    public static Field<double?> VarSamp<T>(Field<T> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.VarSamp, SqlTypes.NullableFloat64, false, value);

    /// <summary>Computes the SQL VarSamp aggregate over numeric inputs.</summary>
    public static Field<double?> VarSamp<T>(Field<T?> value) where T : struct, INumber<T> =>
        NumericSetAggregate(AggregateId.VarSamp, SqlTypes.NullableFloat64, false, value);

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<double?> PercentileCont<T>(Field<T> percentile) where T : struct, INumber<T> =>
        PercentileField(AggregateId.PercentileCont, percentile, SqlTypes.NullableFloat64);

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<double?> PercentileCont<T>(T percentile) where T : struct, INumber<T> =>
        PercentileCont(ExpressionOperand.Capture(percentile, SqlTypes.Define<T>(ExtendedNumeric.TypeFor<T>())));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<double?> PercentileCont<T>(Param<T> percentile) where T : struct, INumber<T> =>
        PercentileCont(ExpressionOperand.Parameter(percentile));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<decimal?> PercentileDisc<T>(Field<T> percentile) where T : struct, INumber<T> =>
        PercentileField(AggregateId.PercentileDisc, percentile, SqlTypes.NullableDecimal);

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<decimal?> PercentileDisc<T>(T percentile) where T : struct, INumber<T> =>
        PercentileDisc(ExpressionOperand.Capture(percentile, SqlTypes.Define<T>(ExtendedNumeric.TypeFor<T>())));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<decimal?> PercentileDisc<T>(Param<T> percentile) where T : struct, INumber<T> =>
        PercentileDisc(ExpressionOperand.Parameter(percentile));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<double?> ApproxPercentileCont<T>(Field<T> percentile) where T : struct, INumber<T> =>
        PercentileField(AggregateId.ApproxPercentileCont, percentile, SqlTypes.NullableFloat64);

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<double?> ApproxPercentileCont<T>(T percentile) where T : struct, INumber<T> =>
        ApproxPercentileCont(ExpressionOperand.Capture(percentile, SqlTypes.Define<T>(ExtendedNumeric.TypeFor<T>())));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<double?> ApproxPercentileCont<T>(Param<T> percentile) where T : struct, INumber<T> =>
        ApproxPercentileCont(ExpressionOperand.Parameter(percentile));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<decimal?> ApproxPercentileDisc<T>(Field<T> percentile) where T : struct, INumber<T> =>
        PercentileField(AggregateId.ApproxPercentileDisc, percentile, SqlTypes.NullableDecimal);

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<decimal?> ApproxPercentileDisc<T>(T percentile) where T : struct, INumber<T> =>
        ApproxPercentileDisc(ExpressionOperand.Capture(percentile, SqlTypes.Define<T>(ExtendedNumeric.TypeFor<T>())));

    /// <summary>Declares a percentile as an ordered-set aggregate with a separate ordering key.</summary>
    public static Field<decimal?> ApproxPercentileDisc<T>(Param<T> percentile) where T : struct, INumber<T> =>
        ApproxPercentileDisc(ExpressionOperand.Parameter(percentile));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAgg<T>(Field<T> value) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, false, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAgg<T>(Field<T> value, string separator) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, false, null, value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAgg<T>(Field<T> value, Param<string> separator) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, false, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAgg<T>(Field<T> value, Field<string> separator) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, false, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAggDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, true, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAggDistinct<T>(Field<T> value, string separator) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, true, null, value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAggDistinct<T>(Field<T> value, Param<string> separator) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, true, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> ListAggDistinct<T>(Field<T> value, Field<string> separator) =>
        AggregateField(AggregateId.ListAgg, SqlTypes.NullableText, true, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAgg<T>(Field<T> value) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, false, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAgg<T>(Field<T> value, string separator) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, false, null, value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAgg<T>(Field<T> value, Param<string> separator) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, false, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAgg<T>(Field<T> value, Field<string> separator) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, false, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAggDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, true, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAggDistinct<T>(Field<T> value, string separator) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, true, null, value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAggDistinct<T>(Field<T> value, Param<string> separator) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, true, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> StringAggDistinct<T>(Field<T> value, Field<string> separator) =>
        AggregateField(AggregateId.StringAgg, SqlTypes.NullableText, true, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcat<T>(Field<T> value) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, false, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcat<T>(Field<T> value, string separator) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, false, null, value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcat<T>(Field<T> value, Param<string> separator) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, false, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcat<T>(Field<T> value, Field<string> separator) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, false, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcatDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, true, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcatDistinct<T>(Field<T> value, string separator) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, true, null, value, ExpressionOperand.Capture(separator, SqlTypes.Text));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcatDistinct<T>(Field<T> value, Param<string> separator) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, true, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<string?> GroupConcatDistinct<T>(Field<T> value, Field<string> separator) =>
        AggregateField(AggregateId.GroupConcat, SqlTypes.NullableText, true, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAgg<T>(Field<T> value) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, false, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAgg<T>(Field<T> value, byte[] separator) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, false, null, value, ExpressionOperand.Capture(separator, SqlTypes.Binary));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAgg<T>(Field<T> value, Param<byte[]> separator) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, false, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAgg<T>(Field<T> value, Field<byte[]> separator) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, false, null, value, separator);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAggDistinct<T>(Field<T> value) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, true, null, value);

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAggDistinct<T>(Field<T> value, byte[] separator) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, true, null, value, ExpressionOperand.Capture(separator, SqlTypes.Binary));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAggDistinct<T>(Field<T> value, Param<byte[]> separator) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, true, null, value, ExpressionOperand.Parameter(separator));

    /// <summary>Concatenates ordered non-NULL inputs with the aggregate’s declared separator.</summary>
    public static Field<byte[]?> BinaryListAggDistinct<T>(Field<T> value, Field<byte[]> separator) =>
        AggregateField(AggregateId.BinaryListAgg, SqlTypes.NullableBinary, true, null, value, separator);

    /// <summary>Computes SQL BoolAnd over three-valued inputs.</summary>
    public static Field<bool?> BoolAnd(Field<bool> value) =>
        AggregateField(AggregateId.BoolAnd, SqlTypes.NullableBoolean, false, null, value);

    /// <summary>Computes SQL BoolAnd over three-valued inputs.</summary>
    public static Field<bool?> BoolAnd(Field<bool?> value) =>
        AggregateField(AggregateId.BoolAnd, SqlTypes.NullableBoolean, false, null, value);

    /// <summary>Computes SQL BoolAnd over three-valued inputs.</summary>
    public static Field<bool?> BoolAnd(Condition condition) =>
        AggregateCondition(AggregateId.BoolAnd, condition);

    /// <summary>Computes SQL BoolOr over three-valued inputs.</summary>
    public static Field<bool?> BoolOr(Field<bool> value) =>
        AggregateField(AggregateId.BoolOr, SqlTypes.NullableBoolean, false, null, value);

    /// <summary>Computes SQL BoolOr over three-valued inputs.</summary>
    public static Field<bool?> BoolOr(Field<bool?> value) =>
        AggregateField(AggregateId.BoolOr, SqlTypes.NullableBoolean, false, null, value);

    /// <summary>Computes SQL BoolOr over three-valued inputs.</summary>
    public static Field<bool?> BoolOr(Condition condition) =>
        AggregateCondition(AggregateId.BoolOr, condition);

    /// <summary>Computes SQL Every over three-valued inputs.</summary>
    public static Field<bool?> Every(Field<bool> value) =>
        AggregateField(AggregateId.Every, SqlTypes.NullableBoolean, false, null, value);

    /// <summary>Computes SQL Every over three-valued inputs.</summary>
    public static Field<bool?> Every(Field<bool?> value) =>
        AggregateField(AggregateId.Every, SqlTypes.NullableBoolean, false, null, value);

    /// <summary>Computes SQL Every over three-valued inputs.</summary>
    public static Field<bool?> Every(Condition condition) =>
        AggregateCondition(AggregateId.Every, condition);

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitAndAgg<T>(Field<T> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitAndAgg, value, SqlTypes.Nullable(value.Type));

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitAndAgg<T>(Field<T?> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitAndAgg, value, value.Type);

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitNandAgg<T>(Field<T> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitNandAgg, value, SqlTypes.Nullable(value.Type));

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitNandAgg<T>(Field<T?> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitNandAgg, value, value.Type);

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitNorAgg<T>(Field<T> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitNorAgg, value, SqlTypes.Nullable(value.Type));

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitNorAgg<T>(Field<T?> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitNorAgg, value, value.Type);

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitOrAgg<T>(Field<T> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitOrAgg, value, SqlTypes.Nullable(value.Type));

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitOrAgg<T>(Field<T?> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitOrAgg, value, value.Type);

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitXNorAgg<T>(Field<T> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitXNorAgg, value, SqlTypes.Nullable(value.Type));

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitXNorAgg<T>(Field<T?> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitXNorAgg, value, value.Type);

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitXorAgg<T>(Field<T> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitXorAgg, value, SqlTypes.Nullable(value.Type));

    /// <summary>Aggregates signed integer bit patterns, retaining the input width.</summary>
    public static Field<T?> BitXorAgg<T>(Field<T?> value) where T : struct, IBinaryInteger<T> =>
        IntegralAggregate(AggregateId.BitXorAgg, value, value.Type);

    internal static Field<T> DistinctAggregate<T>(Field<T> source) =>
        new(source.Type, SqlSemanticBuilder.AsAggregate(source.Node) with { Distinct = true }, source.Captured);

    internal static Field<TOut> OrderedValueAggregate<T, TOut>(AggregateId id, Field<T> value, SqlType<TOut> target,
        bool distinct, bool orderable, IField? key)
    {
        if (orderable) SqlSemanticBuilder.RequireOrderable(key?.TypeDescriptor ?? value.TypeDescriptor);
        var conversion = SqlSemanticBuilder.EffectiveConversion(value.Node);
        return key is null ? AggregateField(id, target, distinct, conversion, value)
            : AggregateField(id, target, distinct, conversion, value, key);
    }

    internal static Field<TOut> IntegralAggregate<T, TOut>(AggregateId id, Field<T> value, SqlType<TOut> result)
    {
        if (value.TypeDescriptor.Id.Value is not ("int16" or "int32" or "int64" or "uint64"))
            throw SqlSemanticBuilder.UnsupportedType("Aggregate.Integral");
        return AggregateField(id, result, false, null, value);
    }

    internal static Field<TResult> NumericSetAggregate<TResult>(AggregateId id, SqlType<TResult> result,
        bool distinct, params IField[] values)
    {
        foreach (var value in values) ExtendedNumeric.Check(value.TypeDescriptor);
        return AggregateField(id, result, distinct, null, values);
    }

    private static Field<TResult> PercentileField<T, TResult>(AggregateId id, Field<T> value, SqlType<TResult> result) where T : struct, INumber<T>
    {
        ExtendedNumeric.Check(value.TypeDescriptor);
        SqlSemanticBuilder.RequirePercentile(value.Node);
        return NumericSetAggregate(id, result, false, value);
    }

    private static Field<bool?> AggregateCondition(AggregateId id, Condition condition) =>
        new(SqlTypes.NullableBoolean, SqlSemanticBuilder.AggregateCall(id, [condition.Node], false, null,
            [], SqlTypes.NullableBoolean.Descriptor, null), condition.Captured);

    internal static Field<T> AggregateField<T>(AggregateId id, SqlType<T> result, bool distinct,
        string? conversion, params IField[] arguments)
    {
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(arguments.Length);
        var captured = ParameterValues.Empty;
        foreach (var field in arguments)
        {
            var payload = QueryProjection.Payload(field);
            nodes.Add(payload.Node);
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        return new(result, SqlSemanticBuilder.AggregateCall(id, nodes.MoveToImmutable(), distinct, null,
            [], result.Descriptor, conversion), captured);
    }
}

internal static class ExtendedNumeric
{
    internal static void Check(SqlTypeDescriptor type)
    {
        if (type.Facets.Domain is not null || type.Id.Value is not ("int16" or "int32" or "int64" or "uint64" or
            "float32" or "float64" or "decimal"))
            throw SqlSemanticBuilder.UnsupportedType("Aggregate.Numeric");
    }

    internal static SqlTypeDescriptor TypeFor<T>() where T : struct, INumber<T> =>
        typeof(T) == typeof(short) ? SqlTypes.Int16.Descriptor :
        typeof(T) == typeof(int) ? SqlTypes.Int32.Descriptor :
        typeof(T) == typeof(long) ? SqlTypes.Int64.Descriptor :
        typeof(T) == typeof(ulong) ? SqlTypes.UInt64.Descriptor :
        typeof(T) == typeof(float) ? SqlTypes.Float32.Descriptor :
        typeof(T) == typeof(double) ? SqlTypes.Float64.Descriptor :
        typeof(T) == typeof(decimal) ? SqlTypes.Decimal.Descriptor :
        throw SqlSemanticBuilder.UnsupportedType("Aggregate.Numeric");
}

internal static partial class SqlSemanticBuilder
{
    internal static void RequirePercentile(SqlNode value)
    {
        if (value is LiteralNode literal)
        {
            bool invalid = literal.Value switch
            {
                TypedLiteral.IntegerValue n => n.Value is < 0 or > 1,
                TypedLiteral.UnsignedValue n => n.Value > 1,
                TypedLiteral.DecimalValue n => n.Value is < 0 or > 1,
                TypedLiteral.DoubleValue n => n.Value is < 0 or > 1 || !double.IsFinite(n.Value),
                TypedLiteral.FloatValue n => n.Value is < 0 or > 1 || !float.IsFinite(n.Value),
                _ => true
            };
            if (invalid) throw SqlSemanticBuilder.InvalidAggregate("Percentile is outside the closed interval zero to one.");
        }
    }
}
