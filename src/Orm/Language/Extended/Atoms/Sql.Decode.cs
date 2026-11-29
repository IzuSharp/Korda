using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Evaluates ordered null-safe DECODE matches with an explicit fallback.</summary>
    public static Field<T> Decode<TValue,T>(Field<TValue> value, Field<T> fallback,
        params (Field<TValue> Search, Field<T> Result)[] branches)
    {
        ArgumentNullException.ThrowIfNull(branches);
        if (branches.Length == 0) throw new KordaOrmException("KORM-QUERY-002", "Decode", "DECODE requires a search/result pair.");
        var arguments = ImmutableArray.CreateBuilder<SqlNode>(2 + branches.Length * 2);
        arguments.Add(value.Node);
        var captures = value.Captured;
        foreach (var (search, result) in branches)
        {
            SqlSemanticBuilder.RequireMatch(value.TypeDescriptor, search.TypeDescriptor, "Decode.Search");
            SqlSemanticBuilder.RequireMatch(fallback.TypeDescriptor, result.TypeDescriptor, "Decode.Result");
            SqlSemanticBuilder.SameConversion(value.Node, search.Node, "Decode.Search.ConversionId");
            SqlSemanticBuilder.SameConversion(fallback.Node, result.Node, "Decode.Result.ConversionId");
            arguments.Add(search.Node);
            arguments.Add(result.Node);
            captures = ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(captures, search.Captured), result.Captured);
        }
        arguments.Add(fallback.Node);
        return new(fallback.Type, SqlSemanticBuilder.Function(FunctionId.Decode, arguments.MoveToImmutable(),
            fallback.TypeDescriptor, SqlSemanticBuilder.EffectiveConversion(fallback.Node), false),
            ParameterValues.MergeCaptured(captures, fallback.Captured));
    }

    /// <summary>Looks up an input among captured match/result pairs with a bound fallback.</summary>
    public static Field<T> Decode<TValue,T>(TValue value, SqlType<TValue> inputType, T fallback, SqlType<T> resultType,
        params (TValue Search, T Result)[] branches) =>
        Decode(ExpressionOperand.Capture(value, inputType), ExpressionOperand.Capture(fallback, resultType),
            branches.Select(p => (ExpressionOperand.Capture(p.Search, inputType), ExpressionOperand.Capture(p.Result, resultType))).ToArray());

    /// <summary>Selects from an array of captured scalar values using a typed one-based index.</summary>
    public static Field<TResult> Choose<T,TResult>(Field<int> index, SqlType<T> source, SqlType<TResult> result, params T[] values) =>
        Choose(index, result, values.Select(value => ExpressionOperand.Capture(value, source)).ToArray());

    /// <summary>Selects from captured scalar values with a bound one-based index.</summary>
    public static Field<TResult> Choose<T,TResult>(int index, SqlType<T> source, SqlType<TResult> result, params T[] values) =>
        Choose(ExpressionOperand.Capture(index, SqlTypes.Int32), source, result, values);

    /// <summary>Returns the first non-NULL value among the supplied typed SQL fields.</summary>
    public static Field<T> Coalesce<T>(Field<T> first, Field<T> second, params Field<T>[] rest) =>
        Coalesce([first, second, .. rest]);

    /// <summary>Captures each COALESCE operand once using the specified type.</summary>
    public static Field<T> Coalesce<T>(SqlType<T> type, T first, T second, params T[] rest) =>
        Coalesce([ExpressionOperand.Capture(first, type), ExpressionOperand.Capture(second, type),
            .. rest.Select(v => ExpressionOperand.Capture(v, type))]);
}

public static partial class FieldOperations
{
    /// <summary>Applies the declared comparison and the subquery's ANY/ALL policy.</summary>
    public static Condition Compare<T>(this Field<T> left, ComparisonKind operation, QuantifiedQuery<T> query) =>
        new(SqlSemanticBuilder.QuantifiedSubquery(operation, left.Node, [left.TypeDescriptor],
            [SqlSemanticBuilder.EffectiveConversion(left.Node)], query.Quantifier, query.Query.Node, query.Query.Projection.Shape),
            ParameterValues.MergeCaptured(left.Captured, query.Query.Captured));
}
