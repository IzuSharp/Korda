namespace Korda.Orm;

/// <summary>Reorders operands of SQL operators whose source declares a commutative or converse form.</summary>
public static class CommutativeOperators
{
    /// <summary>Swaps both operands of a symmetric scalar, row or Boolean predicate.</summary>
    public static Condition Swap(this Condition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        SqlNode result = condition.Node switch
        {
            CompareNode c when Symmetric(c.Comparison) => c with { Left = c.Right, Right = c.Left },
            RowCompareNode r when Symmetric(r.Comparison) => r with { Left = r.Right, Right = r.Left },
            JunctionNode j => j with { Left = j.Right, Right = j.Left },
            PredicateNode { Operation: PredicateOperation.Xor, Arguments: [var left, var right] } p =>
                p with { Arguments = [right, left] },
            _ => throw NonCommutative()
        };
        return new(result, condition.Captured);
    }

    /// <summary>Swaps the two operands of SQL addition, multiplication or a commutative bitwise function.</summary>
    public static Field<T> Swap<T>(this Field<T> field)
    {
        ArgumentNullException.ThrowIfNull(field);
        SqlNode result = field.Node switch
        {
            ArithmeticNode { Operation: ArithmeticKind.Add or ArithmeticKind.Multiply, Right: { } right } a =>
                a with { Left = right, Right = a.Left },
            FunctionNode { Function: FunctionId.BitAnd or FunctionId.BitNand or FunctionId.BitNor or FunctionId.BitOr or
                FunctionId.BitXNor or FunctionId.BitXor, Arguments: [var left, var right] } f =>
                f with { Arguments = [right, left] },
            _ => throw NonCommutative()
        };
        return new(field.Type, result, field.Captured);
    }

    /// <summary>Returns the converse of a commutative scalar operator by swapping its two arguments.</summary>
    public static Field<T> Converse<T>(this Field<T> field) => field.Swap();

    private static bool Symmetric(ComparisonKind kind) =>
        kind is ComparisonKind.Eq or ComparisonKind.Ne or ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom;

    private static KordaOrmException NonCommutative() =>
        new("KORM-QUERY-002", "Operator.Swap", "The supplied SQL operator has no commutative form.");
}
