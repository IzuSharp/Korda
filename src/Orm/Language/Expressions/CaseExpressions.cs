// SQL reference: jOOQ 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177), Apache-2.0.
// CaseSearched, CaseSimple. Independently implemented for immutable C# handles and frozen parameters.
namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Begins a searched CASE with the specified result type.</summary>
    public static CaseBuilder<T> Case<T>(SqlType<T> resultType) =>
        new(SqlSemanticBuilder.Case(CaseKind.Searched, null, [], null, resultType.Descriptor, null),
            resultType, ParameterValues.Empty);

    /// <summary>Begins a simple CASE that evaluates one typed operand.</summary>
    public static SimpleCaseBuilder<TValue, TResult> Case<TValue, TResult>(Field<TValue> value, SqlType<TResult> resultType) =>
        new(SqlSemanticBuilder.Case(CaseKind.Simple, value.Node, [], null, resultType.Descriptor, null),
            value.Type, resultType, value.Captured);
}

/// <summary>Appends and finalizes immutable searched and simple CASE expressions.</summary>
public static partial class CaseOperations
{
    /// <summary>Appends one ordered CASE branch.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> c, Condition condition, T result) =>
        When(c, condition, ExpressionOperand.Capture(result, c.ResultType));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> c, Condition condition, Param<T> result) =>
        When(c, condition, ExpressionOperand.Parameter(result));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static CaseBuilder<T> When<T>(this CaseBuilder<T> c, Condition condition, Field<T> result)
    {
        var node = SqlSemanticBuilder.CaseWhen(c.Node, condition.Node, result.Node, result.TypeDescriptor);
        return new(node, c.ResultType,
            ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(c.Captured, condition.Captured), result.Captured));
    }

    /// <summary>Closes the CASE with an explicit fallback.</summary>
    public static Field<T> Else<T>(this CaseBuilder<T> c, T result) =>
        Else(c, ExpressionOperand.Capture(result, c.ResultType));

    /// <summary>Closes the CASE with an explicit fallback.</summary>
    public static Field<T> Else<T>(this CaseBuilder<T> c, Param<T> result) =>
        Else(c, ExpressionOperand.Parameter(result));

    /// <summary>Closes the CASE with an explicit fallback.</summary>
    public static Field<T> Else<T>(this CaseBuilder<T> c, Field<T> result) =>
        new(c.ResultType, SqlSemanticBuilder.CaseElse(c.Node, result.Node, result.TypeDescriptor),
            ParameterValues.MergeCaptured(c.Captured, result.Captured));

    /// <summary>Closes the CASE without ELSE, allowing a NULL result when no branch matches.</summary>
    public static Field<T?> End<T>(this CaseBuilder<T> c) where T : struct =>
        Close(c.Node, c.Captured, SqlTypes.Nullable(c.ResultType));

    /// <summary>Closes the CASE without ELSE, allowing a NULL result when no branch matches.</summary>
    public static Field<T?> End<T>(this CaseBuilder<T?> c) where T : struct =>
        Close(c.Node, c.Captured, c.ResultType);

    /// <summary>Closes the CASE without ELSE, allowing a NULL result when no branch matches.</summary>
    public static Field<T?> EndReference<T>(this CaseBuilder<T> c) where T : class? =>
        Close(c.Node, c.Captured, Sql.ReferenceResult(c.ResultType));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, TValue match, TResult result) =>
        When(c, ExpressionOperand.Capture(match, c.OperandType), ExpressionOperand.Capture(result, c.ResultType));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, TValue match, Param<TResult> result) =>
        When(c, ExpressionOperand.Capture(match, c.OperandType), ExpressionOperand.Parameter(result));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, TValue match, Field<TResult> result) =>
        When(c, ExpressionOperand.Capture(match, c.OperandType), result);

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Param<TValue> match, TResult result) =>
        When(c, ExpressionOperand.Parameter(match), ExpressionOperand.Capture(result, c.ResultType));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Param<TValue> match, Param<TResult> result) =>
        When(c, ExpressionOperand.Parameter(match), ExpressionOperand.Parameter(result));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Param<TValue> match, Field<TResult> result) =>
        When(c, ExpressionOperand.Parameter(match), result);

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Field<TValue> match, TResult result) =>
        When(c, match, ExpressionOperand.Capture(result, c.ResultType));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Field<TValue> match, Param<TResult> result) =>
        When(c, match, ExpressionOperand.Parameter(result));

    /// <summary>Appends one ordered CASE branch.</summary>
    public static SimpleCaseBuilder<TValue, TResult> When<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Field<TValue> match, Field<TResult> result)
    {
        SqlSemanticBuilder.RequireMatch(c.OperandType.Descriptor, match.TypeDescriptor, "Case.When");
        var node = SqlSemanticBuilder.CaseWhen(c.Node, match.Node, result.Node, result.TypeDescriptor);
        return new(node, c.OperandType, c.ResultType,
            ParameterValues.MergeCaptured(ParameterValues.MergeCaptured(c.Captured, match.Captured), result.Captured));
    }

    /// <summary>Closes the CASE with an explicit fallback.</summary>
    public static Field<TResult> Else<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, TResult result) =>
        Else(c, ExpressionOperand.Capture(result, c.ResultType));

    /// <summary>Closes the CASE with an explicit fallback.</summary>
    public static Field<TResult> Else<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Param<TResult> result) =>
        Else(c, ExpressionOperand.Parameter(result));

    /// <summary>Closes the CASE with an explicit fallback.</summary>
    public static Field<TResult> Else<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c, Field<TResult> result) =>
        new(c.ResultType, SqlSemanticBuilder.CaseElse(c.Node, result.Node, result.TypeDescriptor),
            ParameterValues.MergeCaptured(c.Captured, result.Captured));

    /// <summary>Closes the CASE without ELSE, allowing a NULL result when no branch matches.</summary>
    public static Field<TResult?> End<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c) where TResult : struct =>
        Close(c.Node, c.Captured, SqlTypes.Nullable(c.ResultType));

    /// <summary>Closes the CASE without ELSE, allowing a NULL result when no branch matches.</summary>
    public static Field<TResult?> End<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult?> c) where TResult : struct =>
        Close(c.Node, c.Captured, c.ResultType);

    /// <summary>Closes the CASE without ELSE, allowing a NULL result when no branch matches.</summary>
    public static Field<TResult?> EndReference<TValue, TResult>(this SimpleCaseBuilder<TValue, TResult> c) where TResult : class? =>
        Close(c.Node, c.Captured, Sql.ReferenceResult(c.ResultType));

    internal static Field<T> Close<T>(CaseNode node, ParameterValues captured, SqlType<T> result) =>
        new(result, SqlSemanticBuilder.CaseEnd(node, result.Descriptor), captured);
}

internal static partial class SqlSemanticBuilder
{
    internal static CaseNode CaseWhen(CaseNode node, SqlNode test, SqlNode value, SqlTypeDescriptor type)
    {
        RequireMatch(node.ResultType, type, "Case.When.Result");
        if (!node.Branches.IsEmpty) SameConversion(node.Branches[0].Result, value, "Case.When.ConversionId");
        return node with { Branches = node.Branches.Add(new(test, value)), ConversionId = EffectiveConversion(value) };
    }

    internal static CaseNode CaseElse(CaseNode node, SqlNode value, SqlTypeDescriptor type)
    {
        RequireBranch(node);
        RequireMatch(node.ResultType, type, "Case.Else.Result");
        SameConversion(node.Branches[0].Result, value, "Case.Else.ConversionId");
        return node with { Else = value };
    }

    internal static CaseNode CaseEnd(CaseNode node, SqlTypeDescriptor result)
    {
        RequireBranch(node);
        return node with { ResultType = result };
    }

    private static void RequireBranch(CaseNode node)
    {
        if (node.Branches.IsEmpty)
            throw new KordaOrmException("KORM-QUERY-002", "Case", "CASE requires at least one WHEN branch.");
    }
}
