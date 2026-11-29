using System.Collections.Immutable;
using System.Numerics;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Computes a fractional rank over a window.</summary>
    public static Field<double> PercentRank() =>
        WindowValue(FunctionId.PercentRank, SqlTypes.Float64, [], null, null, null);

    /// <summary>Computes a fractional rank over a window.</summary>
    public static Field<double> CumeDist() =>
        WindowValue(FunctionId.CumeDist, SqlTypes.Float64, [], null, null, null);

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<long> Rank(params IField[] values) =>
        HypotheticalRank(AggregateId.Rank, SqlTypes.Int64, values);

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<long> Rank(IEnumerable<IField> values) =>
        HypotheticalRank(AggregateId.Rank, SqlTypes.Int64, values.ToArray());

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<long> DenseRank(params IField[] values) =>
        HypotheticalRank(AggregateId.DenseRank, SqlTypes.Int64, values);

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<long> DenseRank(IEnumerable<IField> values) =>
        HypotheticalRank(AggregateId.DenseRank, SqlTypes.Int64, values.ToArray());

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<double> CumeDist(params IField[] values) =>
        HypotheticalRank(AggregateId.CumeDist, SqlTypes.Float64, values);

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<double> CumeDist(IEnumerable<IField> values) =>
        HypotheticalRank(AggregateId.CumeDist, SqlTypes.Float64, values.ToArray());

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<double> PercentRank(params IField[] values) =>
        HypotheticalRank(AggregateId.PercentRank, SqlTypes.Float64, values);

    /// <summary>Ranks the supplied hypothetical row using the following WITHIN GROUP order.</summary>
    public static Field<double> PercentRank(IEnumerable<IField> values) =>
        HypotheticalRank(AggregateId.PercentRank, SqlTypes.Float64, values.ToArray());

    /// <summary>Distributes rows of a window among the requested number of buckets.</summary>
    public static Field<long> Ntile(int buckets) =>
        Ntile(ExpressionOperand.Capture(buckets, SqlTypes.Int32));

    /// <summary>Distributes rows of a window among the requested number of buckets.</summary>
    public static Field<long> Ntile(Param<int> buckets) =>
        Ntile(ExpressionOperand.Parameter(buckets));

    /// <summary>Distributes rows of a window among the requested number of buckets.</summary>
    public static Field<long> Ntile(Field<int> buckets) =>
        WindowValue(FunctionId.Ntile, SqlTypes.Int64, [buckets], null, null, null);

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> FirstValue<T>(Field<T> value) where T : struct =>
        WindowValue(FunctionId.FirstValue, SqlTypes.Nullable(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LastValue<T>(Field<T> value) where T : struct =>
        WindowValue(FunctionId.LastValue, SqlTypes.Nullable(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValue<T>(Field<T> value, int offset) where T : struct =>
        WindowValue(FunctionId.NthValue, SqlTypes.Nullable(value.Type), [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValue<T>(Field<T> value, Param<int> offset) where T : struct =>
        WindowValue(FunctionId.NthValue, SqlTypes.Nullable(value.Type), [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValue<T>(Field<T> value, Field<int> offset) where T : struct =>
        WindowValue(FunctionId.NthValue, SqlTypes.Nullable(value.Type), [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T> value) where T : struct =>
        WindowValue(FunctionId.Lead, SqlTypes.Nullable(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T> value, int offset) where T : struct =>
        WindowValue(FunctionId.Lead, SqlTypes.Nullable(value.Type), [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T> value, Param<int> offset) where T : struct =>
        WindowValue(FunctionId.Lead, SqlTypes.Nullable(value.Type), [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T> value, Field<int> offset) where T : struct =>
        WindowValue(FunctionId.Lead, SqlTypes.Nullable(value.Type), [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, int offset, T fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, int offset, Param<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, int offset, Field<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, Param<int> offset, T fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, Param<int> offset, Param<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, Param<int> offset, Field<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, Field<int> offset, T fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, Field<int> offset, Param<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lead<T>(Field<T> value, Field<int> offset, Field<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T> value) where T : struct =>
        WindowValue(FunctionId.Lag, SqlTypes.Nullable(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T> value, int offset) where T : struct =>
        WindowValue(FunctionId.Lag, SqlTypes.Nullable(value.Type), [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T> value, Param<int> offset) where T : struct =>
        WindowValue(FunctionId.Lag, SqlTypes.Nullable(value.Type), [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T> value, Field<int> offset) where T : struct =>
        WindowValue(FunctionId.Lag, SqlTypes.Nullable(value.Type), [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, int offset, T fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, int offset, Param<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, int offset, Field<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, Param<int> offset, T fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, Param<int> offset, Param<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, Param<int> offset, Field<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, Field<int> offset, T fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, Field<int> offset, Param<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> Lag<T>(Field<T> value, Field<int> offset, Field<T> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> FirstValue<T>(Field<T?> value) where T : struct =>
        WindowValue(FunctionId.FirstValue, value.Type, [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LastValue<T>(Field<T?> value) where T : struct =>
        WindowValue(FunctionId.LastValue, value.Type, [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValue<T>(Field<T?> value, int offset) where T : struct =>
        WindowValue(FunctionId.NthValue, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValue<T>(Field<T?> value, Param<int> offset) where T : struct =>
        WindowValue(FunctionId.NthValue, value.Type, [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValue<T>(Field<T?> value, Field<int> offset) where T : struct =>
        WindowValue(FunctionId.NthValue, value.Type, [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, int offset) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Param<int> offset) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Field<int> offset) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, int offset, T? fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, int offset, Param<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, int offset, Field<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Param<int> offset, T? fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Param<int> offset, Param<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Param<int> offset, Field<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Field<int> offset, T? fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Field<int> offset, Param<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lead<T>(Field<T?> value, Field<int> offset, Field<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, int offset) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Param<int> offset) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Field<int> offset) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, int offset, T? fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, int offset, Param<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, int offset, Field<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Param<int> offset, T? fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Param<int> offset, Param<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Param<int> offset, Field<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Field<int> offset, T? fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Field<int> offset, Param<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> Lag<T>(Field<T?> value, Field<int> offset, Field<T?> fallback) where T : struct =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> FirstValueReference<T>(Field<T> value) where T : class? =>
        WindowValue(FunctionId.FirstValue, ReferenceResult(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LastValueReference<T>(Field<T> value) where T : class? =>
        WindowValue(FunctionId.LastValue, ReferenceResult(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValueReference<T>(Field<T> value, int offset) where T : class? =>
        WindowValue(FunctionId.NthValue, ReferenceResult(value.Type), [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValueReference<T>(Field<T> value, Param<int> offset) where T : class? =>
        WindowValue(FunctionId.NthValue, ReferenceResult(value.Type), [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> NthValueReference<T>(Field<T> value, Field<int> offset) where T : class? =>
        WindowValue(FunctionId.NthValue, ReferenceResult(value.Type), [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LeadReference<T>(Field<T> value) where T : class? =>
        WindowValue(FunctionId.Lead, ReferenceResult(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LeadReference<T>(Field<T> value, int offset) where T : class? =>
        WindowValue(FunctionId.Lead, ReferenceResult(value.Type), [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LeadReference<T>(Field<T> value, Param<int> offset) where T : class? =>
        WindowValue(FunctionId.Lead, ReferenceResult(value.Type), [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LeadReference<T>(Field<T> value, Field<int> offset) where T : class? =>
        WindowValue(FunctionId.Lead, ReferenceResult(value.Type), [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, int offset, T fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, int offset, Param<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, int offset, Field<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, Param<int> offset, T fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, Param<int> offset, Param<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, Param<int> offset, Field<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], ExpressionOperand.Parameter(offset), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, Field<int> offset, T fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, Field<int> offset, Param<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LeadReference<T>(Field<T> value, Field<int> offset, Field<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lead, value.Type, [value], offset, fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LagReference<T>(Field<T> value) where T : class? =>
        WindowValue(FunctionId.Lag, ReferenceResult(value.Type), [value], null, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LagReference<T>(Field<T> value, int offset) where T : class? =>
        WindowValue(FunctionId.Lag, ReferenceResult(value.Type), [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LagReference<T>(Field<T> value, Param<int> offset) where T : class? =>
        WindowValue(FunctionId.Lag, ReferenceResult(value.Type), [value], ExpressionOperand.Parameter(offset), null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T?> LagReference<T>(Field<T> value, Field<int> offset) where T : class? =>
        WindowValue(FunctionId.Lag, ReferenceResult(value.Type), [value], offset, null, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, int offset, T fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, int offset, Param<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, int offset, Field<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Capture(offset, SqlTypes.Int32), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, Param<int> offset, T fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, Param<int> offset, Param<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, Param<int> offset, Field<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], ExpressionOperand.Parameter(offset), fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, Field<int> offset, T fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, ExpressionOperand.Capture(fallback, value.Type), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, Field<int> offset, Param<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, ExpressionOperand.Parameter(fallback), SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Retrieves a typed value from the ordered SQL window.</summary>
    public static Field<T> LagReference<T>(Field<T> value, Field<int> offset, Field<T> fallback) where T : class? =>
        WindowValue(FunctionId.Lag, value.Type, [value], offset, fallback, SqlSemanticBuilder.EffectiveConversion(value.Node));

    /// <summary>Computes the ratio of an input to the sum over its SQL window.</summary>
    public static Field<decimal?> RatioToReport<T>(T value) where T : struct, INumber<T> =>
        RatioToReport(ExpressionOperand.Capture(value, SqlTypes.Define<T>(ExtendedNumeric.TypeFor<T>())));

    /// <summary>Computes the ratio of an input to the sum over its SQL window.</summary>
    public static Field<decimal?> RatioToReport<T>(Param<T> value) where T : struct, INumber<T> =>
        RatioToReport(ExpressionOperand.Parameter(value));

    /// <summary>Computes the ratio of an input to the sum over its SQL window.</summary>
    public static Field<decimal?> RatioToReport<T>(Field<T> value) where T : struct, INumber<T> =>
        WindowValue(FunctionId.RatioToReport, SqlTypes.NullableDecimal, [value], null, null, null);

    /// <summary>Computes the ratio of an input to the sum over its SQL window.</summary>
    public static Field<decimal?> RatioToReport<T>(Field<T?> value) where T : struct, INumber<T> =>
        WindowValue(FunctionId.RatioToReport, SqlTypes.NullableDecimal, [value], null, null, null);

    private static Field<T> HypotheticalRank<T>(AggregateId kind, SqlType<T> result, IField[] values)
    {
        if (values.Length == 0) throw SqlSemanticBuilder.InvalidAggregate("A hypothetical-set aggregate requires a row.");
        foreach (var value in values) SqlSemanticBuilder.RequireOrderable(value.TypeDescriptor);
        return AggregateField(kind, result, false, null, values);
    }

    private static Field<T> WindowValue<T>(FunctionId function, SqlType<T> result, IField[] fields,
        Field<int>? offset, IField? fallback, string? conversion)
    {
        if (offset is not null) SqlSemanticBuilder.RequireMatch(SqlTypes.Int32.Descriptor, offset.TypeDescriptor, "Window.Offset");
        var arguments = fields.Select(f => QueryProjection.Payload(f).Node).ToImmutableArray();
        var captures = RowSemantics.Captures(fields);
        var child = SqlSemanticBuilder.Function(function, arguments, result.Descriptor, conversion, false);
        if (offset is null) return new(result, child, captures);
        captures = ParameterValues.MergeCaptured(captures, offset.Captured);
        IFieldPayload? alternative = fallback is null ? null : QueryProjection.Payload(fallback);
        if (fallback is not null && alternative is not null)
        {
            SqlSemanticBuilder.RequireMatch(fields[0].TypeDescriptor, fallback.TypeDescriptor, "Window.Default");
            SqlSemanticBuilder.SameConversion(arguments[0], alternative.Node, "Window.Default.ConversionId");
            captures = ParameterValues.MergeCaptured(captures, alternative.Captured);
        }
        return new(result, new WindowCallNode(child, null, null, NullTreatment.Default, WindowValueOrigin.Default,
            offset.Node, alternative?.Node, result.Descriptor, conversion), captures);
    }
}

/// <summary>Applies SQL window value modifiers before OVER.</summary>
public static class WindowValueOperations
{
    /// <summary>Specifies the requested SQL window value modifier.</summary>
    public static Field<T> IgnoreNulls<T>(this Field<T> value) =>
        WindowModifier(value, NullTreatment.IgnoreNulls, WindowValueOrigin.Default);

    /// <summary>Specifies the requested SQL window value modifier.</summary>
    public static Field<T> RespectNulls<T>(this Field<T> value) =>
        WindowModifier(value, NullTreatment.RespectNulls, WindowValueOrigin.Default);

    /// <summary>Specifies the requested SQL window value modifier.</summary>
    public static Field<T> FromFirst<T>(this Field<T> value) =>
        WindowModifier(value, NullTreatment.Default, WindowValueOrigin.First);

    /// <summary>Specifies the requested SQL window value modifier.</summary>
    public static Field<T> FromLast<T>(this Field<T> value) =>
        WindowModifier(value, NullTreatment.Default, WindowValueOrigin.Last);

    private static Field<T> WindowModifier<T>(Field<T> field, NullTreatment treatment, WindowValueOrigin origin)
    {
        var call = field.Node as WindowCallNode ?? new WindowCallNode(field.Node, null, null, NullTreatment.Default,
            WindowValueOrigin.Default, null, null, field.TypeDescriptor, SqlSemanticBuilder.EffectiveConversion(field.Node));
        if (call.Function is not FunctionNode fn || fn.Function is not (FunctionId.NthValue or FunctionId.FirstValue or
            FunctionId.LastValue or FunctionId.Lead or FunctionId.Lag) || call.InlineWindow is not null || call.WindowName is not null)
            throw SqlSemanticBuilder.InvalidWindow("This window call does not accept the value modifier.");
        if (origin != WindowValueOrigin.Default)
        {
            if (fn.Function != FunctionId.NthValue || call.Origin != WindowValueOrigin.Default)
                throw SqlSemanticBuilder.InvalidWindow("FROM FIRST or LAST can be declared once on NTH_VALUE.");
            call = call with { Origin = origin };
        }
        if (treatment != NullTreatment.Default)
        {
            if (call.NullTreatment != NullTreatment.Default) throw SqlSemanticBuilder.InvalidWindow("NULL treatment is already set.");
            call = call with { NullTreatment = treatment };
        }
        return new(field.Type, call, field.Captured);
    }
}

internal static partial class SqlSemanticBuilder
{
    static partial void ClassifyAggregateFunction(FunctionId function, ref FunctionCategory? category, ref ExpressionEffects? effects)
    {
        if (function is FunctionId.Rank or FunctionId.DenseRank or FunctionId.RowNumber or FunctionId.PercentRank or FunctionId.CumeDist or
            FunctionId.Ntile or FunctionId.RatioToReport or FunctionId.Lag or FunctionId.Lead or FunctionId.NthValue or
            FunctionId.FirstValue or FunctionId.LastValue)
        {
            category = FunctionCategory.Window;
            effects = new(SqlVolatility.StablePerStatement, true);
        }
    }
}
