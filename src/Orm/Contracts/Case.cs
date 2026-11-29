namespace Korda.Orm;

/// <summary>A searched CASE expression with an explicit result type.</summary>
public sealed class CaseBuilder<T>
{
    internal CaseNode Node { get; }
    internal SqlType<T> ResultType { get; }
    internal ParameterValues Captured { get; }

    internal CaseBuilder(CaseNode node, SqlType<T> resultType, ParameterValues captured) =>
        (Node, ResultType, Captured) = (node, resultType, captured);
}

/// <summary>A simple CASE expression with a single typed comparison operand.</summary>
public sealed class SimpleCaseBuilder<TValue, TResult>
{
    internal CaseNode Node { get; }
    internal SqlType<TValue> OperandType { get; }
    internal SqlType<TResult> ResultType { get; }
    internal ParameterValues Captured { get; }

    internal SimpleCaseBuilder(CaseNode node, SqlType<TValue> operandType, SqlType<TResult> resultType, ParameterValues captured) =>
        (Node, OperandType, ResultType, Captured) = (node, operandType, resultType, captured);
}
