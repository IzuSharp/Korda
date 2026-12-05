// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// RowSubqueryCondition, AbstractAggregateFunction. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

// Evaluation properties follow the SQL operation, independently of CLR capture evaluation.
internal readonly record struct ExpressionEffects(SqlVolatility Volatility, bool MayRaise)
{
    internal bool CanDuplicate => Volatility <= SqlVolatility.StablePerStatement && !MayRaise;

    internal ExpressionEffects With(ExpressionEffects other) =>
        new((SqlVolatility)Math.Max((int)Volatility, (int)other.Volatility), MayRaise || other.MayRaise);
}

internal static partial class SqlSemanticBuilder
{
    static partial void ClassifyScalarFunction(FunctionId function, ref (SqlVolatility Volatility, bool MayRaise)? effects);
    static partial void ClassifyAggregateFunction(FunctionId function, ref FunctionCategory? category, ref ExpressionEffects? effects);

    private static (FunctionCategory? Category, ExpressionEffects Effects) RegisteredFunction(FunctionId id)
    {
        (SqlVolatility Volatility, bool MayRaise)? scalar = null;
        ClassifyScalarFunction(id, ref scalar);
        if (scalar is { } known) return (FunctionCategory.Scalar, new(known.Volatility, known.MayRaise));
        FunctionCategory? category = null;
        ExpressionEffects? effects = null;
        ClassifyAggregateFunction(id, ref category, ref effects);
        return (category, effects ?? new(SqlVolatility.Unknown, true));
    }

    internal static FunctionCategory BuiltInContext(FunctionId function) =>
        TryBuiltInContext(function) ?? throw UnsupportedType("Function.Context");

    internal static FunctionCategory? TryBuiltInContext(FunctionId function) => function switch
    {
        FunctionId.Count or FunctionId.Sum or FunctionId.Avg or FunctionId.Min or FunctionId.Max => FunctionCategory.Aggregate,
        FunctionId.RowNumber or FunctionId.DenseRank or FunctionId.Rank => FunctionCategory.Window,
        FunctionId.Decode or FunctionId.FieldPosition or FunctionId.Greatest or FunctionId.Least or FunctionId.Coalesce or FunctionId.NullIf or FunctionId.Concat or FunctionId.Lower or FunctionId.Upper or FunctionId.Length => FunctionCategory.Scalar,
        _ => RegisteredFunction(function).Category
    };

    internal static ExpressionEffects Effects(SqlNode node)
    {
        ExpressionEffects pure = new(SqlVolatility.Immutable, false);
        return node switch
        {
            TruthNode or LiteralNode or ParameterNode or ColumnNode or PhysicalLocatorNode or SqlVariableNode => pure,
            ScalarSubqueryNode { Query: SelectNode { Projection: [{ Expression: LiteralNode or ParameterNode }],
                From: null, Joins.IsEmpty: true, Where: null, GroupBy.IsEmpty: true, Having: null, Qualify: null,
                Windows.IsEmpty: true, OrderBy.IsEmpty: true, Limit: null, Offset: null, Seek: null, LockClause: null,
                Ctes.IsEmpty: true, Hint: null, Distinct.Kind: SelectDistinctKind.All } } => pure,
            AliasNode n => Effects(n.Expression),
            NullabilityNode n => Effects(n.Value),
            NullTestNode n => Effects(n.Expression),
            NotNode n => Effects(n.Expression),
            JunctionNode n => Effects(n.Left).With(Effects(n.Right)),
            CompareNode n => Effects(n.Left).With(Effects(n.Right)),
            BetweenNode n => Effects(n.Value).With(Effects(n.Lower)).With(Effects(n.Upper)),
            InNode n => Effects(n.Value),
            LikeNode n => Effects(n.Value).With(Effects(n.Pattern)).With(new(SqlVolatility.Immutable, true)),
            RowValueNode n => Children(n.Items, pure),
            RowCompareNode n => Effects(n.Left).With(Effects(n.Right)),
            RowNullTestNode n => Effects(n.Row),
            CastNode n => Effects(n.Value).With(new(SqlVolatility.Immutable, true)),
            ArithmeticNode n => Effects(n.Left).With(n.Right is null ? pure : Effects(n.Right)).With(new(SqlVolatility.Immutable, true)),
            CaseNode n => CaseEffects(n),
            FunctionNode n when n.Function is FunctionId.Decode or FunctionId.FieldPosition or FunctionId.Greatest or FunctionId.Least or FunctionId.Coalesce or FunctionId.NullIf or FunctionId.Lower or FunctionId.Upper or FunctionId.Length =>
                Children(n.Arguments, pure),
            FunctionNode n when n.Function is FunctionId.Rand or FunctionId.Uuid => Children(n.Arguments, new(SqlVolatility.Volatile, false)),
            FunctionNode n => Children(n.Arguments, RegisteredFunction(n.Function).Effects),
            NamedFunctionNode n => Children(n.Arguments, new(n.Volatility, true)),
            SequenceValueNode n => new(n.Volatility, true),
            _ => new(SqlVolatility.Unknown, true)
        };
    }

    private static ExpressionEffects Children(IEnumerable<SqlNode> arguments, ExpressionEffects effects)
    {
        foreach (var node in arguments) effects = effects.With(Effects(node));
        return effects;
    }

    private static ExpressionEffects CaseEffects(CaseNode node)
    {
        var result = node.Operand is null ? new ExpressionEffects(SqlVolatility.Immutable, false) : Effects(node.Operand);
        foreach (var branch in node.Branches)
            result = result.With(Effects(branch.Test)).With(Effects(branch.Result));
        return node.Else is null ? result : result.With(Effects(node.Else));
    }

    internal static void RequireDuplicable(SqlNode expression, string rule, SqlProfile profile)
    {
        if (!Effects(expression).CanDuplicate)
            throw new KordaOrmException("KORM-DIALECT-001", rule,
                "The proposed lowering would repeat a volatile or potentially failing expression.") { Profile = profile };
    }

    // Coalesced existence flags are produced over the same comparison relation. TRUE and
    // FALSE each dominate UNKNOWN in their respective quantifier. Empty input has no flags.
    internal static CaseNode QuantifiedTruth(Quantifier quantifier, SqlNode anyTrue, SqlNode anyFalse, SqlNode anyUnknown)
    {
        bool any = quantifier == Quantifier.Any;
        var type = SqlTypes.NullableBoolean.Descriptor;
        return Case(CaseKind.Searched, null,
            [new(any ? anyTrue : anyFalse, Literal(new TypedLiteral.BooleanValue(any), type)),
             new(anyUnknown, Literal(new TypedLiteral.NullValue(), type))],
            Literal(new TypedLiteral.BooleanValue(!any), type), type, null);
    }

    // Only this closed set has a proved one-argument CASE rewrite for FILTER.
    internal static void RequireNullIgnoringFilter(AggregateId operation, SqlProfile profile)
    {
        if (operation is not (AggregateId.Count or AggregateId.CountDistinct or AggregateId.Sum or
            AggregateId.SumDistinct or AggregateId.Avg or AggregateId.AvgDistinct or AggregateId.Min or
            AggregateId.MinDistinct or AggregateId.Max or AggregateId.MaxDistinct or AggregateId.AnyValue or
            AggregateId.ApproxCountDistinct or AggregateId.ApproxCountLargeDistinct or AggregateId.BoolAnd or
            AggregateId.BoolOr or AggregateId.Every or AggregateId.VarPop or AggregateId.VarSamp or
            AggregateId.StddevPop or AggregateId.StddevSamp or AggregateId.BitAndAgg or AggregateId.BitOrAgg or
            AggregateId.BitXorAgg or AggregateId.BitNandAgg or AggregateId.BitNorAgg or AggregateId.BitXNorAgg))
            throw new KordaOrmException("KORM-DIALECT-001", "aggregate.filter.case",
                "This aggregate requires an operation-specific FILTER lowering.") { Profile = profile };
    }
}
