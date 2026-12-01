using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A row BETWEEN predicate awaiting its inclusive upper bound.</summary>
public sealed class RowBetweenAnd<TRow>
{
    internal TRow Left { get; }
    private readonly Func<TRow,Condition> end;
    internal RowBetweenAnd(TRow left, Func<TRow,Condition> end) => (Left, this.end) = (left, end);
    /// <summary>Completes the predicate with the upper SQL row.</summary>
    public Condition And(TRow upper) => end(upper);
}

public static partial class ExtendedRowOperations
{
    private static Condition RowCompare(RowValueNode left, ParameterValues captured, ComparisonKind op,
        RowValueNode right, ParameterValues other)
    {
        if (!Enum.IsDefined(op)) throw SqlSemanticBuilder.UnsupportedType("Row.Compare");
        return RowSemantics.Compare(left, captured, op, right, other);
    }

    internal static Condition RowQuery<T>(RowValueNode left, ParameterValues captured, ComparisonKind op, Query<T> right)
    {
        if (!Enum.IsDefined(op)) throw SqlSemanticBuilder.UnsupportedType("Row.Compare");
        SqlSemanticBuilder.RowMembership(left, right.Node, right.Projection.Shape, false);
        if (op is ComparisonKind.Lt or ComparisonKind.Le or ComparisonKind.Gt or ComparisonKind.Ge)
            foreach (var item in left.Types) SqlSemanticBuilder.RequireOrderable(item);
        return new(new CompareNode(op, left, right.Node), ParameterValues.MergeCaptured(captured, right.Captured));
    }
}

public static partial class Sql
{
    /// <summary>Preserves the query's ordered positional shape as one multiset-valued field.</summary>
    public static Field<ImmutableArray<T>> AsMultiset<T>(this Query<T> query) => Multiset(query);
    /// <summary>Assigns the externally visible field alias.</summary>
    public static Field<ImmutableArray<T>> AsMultiset<T>(this Query<T> query, string alias) => Multiset(query).As(alias);
    /// <summary>Assigns a single-segment SQL field alias.</summary>
    public static Field<ImmutableArray<T>> AsMultiset<T>(this Query<T> query, SqlName alias) => Multiset(query).As(ColumnSegment(alias));
    /// <summary>Uses another field's statically declared name for this multiset.</summary>
    public static Field<ImmutableArray<T>> AsMultiset<T>(this Query<T> query, IField alias) => Multiset(query).As(ColumnName(alias));
}
