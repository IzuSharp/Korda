using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A typed SQL subquery and its ANY or ALL comparison policy.</summary>
public sealed class QuantifiedQuery<T>
{
    internal Query<T> Query { get; }
    internal Quantifier Quantifier { get; }
    internal QuantifiedQuery(Query<T> query, Quantifier quantifier)
    {
        ArgumentNullException.ThrowIfNull(query);
        Query = query;
        Quantifier = quantifier;
    }
}

public static partial class Sql
{
    /// <summary>Compares a scalar or row to at least one row returned by a SQL subquery.</summary>
    public static QuantifiedQuery<T> Any<T>(Query<T> query) => new(query, Quantifier.Any);

    /// <summary>Compares a scalar or row to every row returned by a SQL subquery.</summary>
    public static QuantifiedQuery<T> All<T>(Query<T> query) => new(query, Quantifier.All);
}

internal static partial class SqlSemanticBuilder
{
    internal static QuantifiedComparisonNode QuantifiedSubquery(ComparisonKind comparison, SqlNode left,
        ImmutableArray<SqlTypeDescriptor> types, ImmutableArray<string?> conversions,
        Quantifier quantifier, QueryNode right, ResultShape shape)
    {
        if (comparison is not (ComparisonKind.Eq or ComparisonKind.Ne or ComparisonKind.Lt or ComparisonKind.Le
            or ComparisonKind.Gt or ComparisonKind.Ge))
            throw new KordaOrmException("KORM-QUERY-002", "QuantifiedComparison", "A quantified comparison requires an ordinary comparison operator.");
        RequireFlat(shape, types.Length);
        for (int i = 0; i < types.Length; i++)
        {
            RequireMatch(types[i], shape.Columns[i].Type, $"QuantifiedComparison.Items[{i}]", allowNullablePair: true);
            if (conversions[i] != shape.Columns[i].ConversionId)
                throw TypeMismatch($"QuantifiedComparison.Items[{i}].ConversionId");
            if (comparison != ComparisonKind.Eq && comparison != ComparisonKind.Ne)
                RequireOrderable(types[i]);
        }
        return new(comparison, left, quantifier, ComparisonSource.Query, right, types.Length, types);
    }
}

public static partial class ExtendedRowOperations
{
    internal static Condition Quantified<TRight>(ComparisonKind comparison, SqlNode left,
        ImmutableArray<SqlTypeDescriptor> types, ImmutableArray<string?> conversions,
        ParameterValues captured, QuantifiedQuery<TRight> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var right = other.Query;
        return new(SqlSemanticBuilder.QuantifiedSubquery(comparison, left, types, conversions, other.Quantifier,
            right.Node, right.Projection.Shape), ParameterValues.MergeCaptured(captured, right.Captured));
    }

    /// <summary>Applies the Eq comparison under the subquery's SQL quantifier.</summary>
    public static Condition Eq<T>(this Field<T> left, QuantifiedQuery<T> right) =>
        Quantified(ComparisonKind.Eq, left.Node, [left.TypeDescriptor], [SqlSemanticBuilder.EffectiveConversion(left.Node)], left.Captured, right);

    /// <summary>Applies the Ne comparison under the subquery's SQL quantifier.</summary>
    public static Condition Ne<T>(this Field<T> left, QuantifiedQuery<T> right) =>
        Quantified(ComparisonKind.Ne, left.Node, [left.TypeDescriptor], [SqlSemanticBuilder.EffectiveConversion(left.Node)], left.Captured, right);

    /// <summary>Applies the Lt comparison under the subquery's SQL quantifier.</summary>
    public static Condition Lt<T>(this Field<T> left, QuantifiedQuery<T> right) =>
        Quantified(ComparisonKind.Lt, left.Node, [left.TypeDescriptor], [SqlSemanticBuilder.EffectiveConversion(left.Node)], left.Captured, right);

    /// <summary>Applies the Le comparison under the subquery's SQL quantifier.</summary>
    public static Condition Le<T>(this Field<T> left, QuantifiedQuery<T> right) =>
        Quantified(ComparisonKind.Le, left.Node, [left.TypeDescriptor], [SqlSemanticBuilder.EffectiveConversion(left.Node)], left.Captured, right);

    /// <summary>Applies the Gt comparison under the subquery's SQL quantifier.</summary>
    public static Condition Gt<T>(this Field<T> left, QuantifiedQuery<T> right) =>
        Quantified(ComparisonKind.Gt, left.Node, [left.TypeDescriptor], [SqlSemanticBuilder.EffectiveConversion(left.Node)], left.Captured, right);

    /// <summary>Applies the Ge comparison under the subquery's SQL quantifier.</summary>
    public static Condition Ge<T>(this Field<T> left, QuantifiedQuery<T> right) =>
        Quantified(ComparisonKind.Ge, left.Node, [left.TypeDescriptor], [SqlSemanticBuilder.EffectiveConversion(left.Node)], left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1>(this RowExpression<T1> left, QuantifiedQuery<Row<T1>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1>(this RowExpression<T1> left, QuantifiedQuery<Row<T1>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1>(this RowExpression<T1> left, QuantifiedQuery<Row<T1>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1>(this RowExpression<T1> left, QuantifiedQuery<Row<T1>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1>(this RowExpression<T1> left, QuantifiedQuery<Row<T1>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1>(this RowExpression<T1> left, QuantifiedQuery<Row<T1>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2>(this RowExpression<T1, T2> left, QuantifiedQuery<Row<T1, T2>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2>(this RowExpression<T1, T2> left, QuantifiedQuery<Row<T1, T2>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2>(this RowExpression<T1, T2> left, QuantifiedQuery<Row<T1, T2>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2>(this RowExpression<T1, T2> left, QuantifiedQuery<Row<T1, T2>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2>(this RowExpression<T1, T2> left, QuantifiedQuery<Row<T1, T2>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2>(this RowExpression<T1, T2> left, QuantifiedQuery<Row<T1, T2>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3>(this RowExpression<T1, T2, T3> left, QuantifiedQuery<Row<T1, T2, T3>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3>(this RowExpression<T1, T2, T3> left, QuantifiedQuery<Row<T1, T2, T3>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3>(this RowExpression<T1, T2, T3> left, QuantifiedQuery<Row<T1, T2, T3>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3>(this RowExpression<T1, T2, T3> left, QuantifiedQuery<Row<T1, T2, T3>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3>(this RowExpression<T1, T2, T3> left, QuantifiedQuery<Row<T1, T2, T3>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3>(this RowExpression<T1, T2, T3> left, QuantifiedQuery<Row<T1, T2, T3>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, QuantifiedQuery<Row<T1, T2, T3, T4>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, QuantifiedQuery<Row<T1, T2, T3, T4>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, QuantifiedQuery<Row<T1, T2, T3, T4>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, QuantifiedQuery<Row<T1, T2, T3, T4>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, QuantifiedQuery<Row<T1, T2, T3, T4>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4>(this RowExpression<T1, T2, T3, T4> left, QuantifiedQuery<Row<T1, T2, T3, T4>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5>(this RowExpression<T1, T2, T3, T4, T5> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6>(this RowExpression<T1, T2, T3, T4, T5, T6> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7>(this RowExpression<T1, T2, T3, T4, T5, T6, T7> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>(this RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> left, QuantifiedQuery<Row<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22>> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Eq comparison componentwise under the SQL quantifier.</summary>
    public static Condition Eq(this RowExpressionN left, QuantifiedQuery<DynamicRecord> right) =>
        Quantified(ComparisonKind.Eq, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ne comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ne(this RowExpressionN left, QuantifiedQuery<DynamicRecord> right) =>
        Quantified(ComparisonKind.Ne, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Lt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Lt(this RowExpressionN left, QuantifiedQuery<DynamicRecord> right) =>
        Quantified(ComparisonKind.Lt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Le comparison componentwise under the SQL quantifier.</summary>
    public static Condition Le(this RowExpressionN left, QuantifiedQuery<DynamicRecord> right) =>
        Quantified(ComparisonKind.Le, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Gt comparison componentwise under the SQL quantifier.</summary>
    public static Condition Gt(this RowExpressionN left, QuantifiedQuery<DynamicRecord> right) =>
        Quantified(ComparisonKind.Gt, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);

    /// <summary>Applies the Ge comparison componentwise under the SQL quantifier.</summary>
    public static Condition Ge(this RowExpressionN left, QuantifiedQuery<DynamicRecord> right) =>
        Quantified(ComparisonKind.Ge, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right);
}
