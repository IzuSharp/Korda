namespace Korda.Orm;

/// <summary>A SQL condition that can evaluate to true, false or unknown.</summary>
public sealed class Condition
{
    internal QueryNode? NullTestSource { get; init; }
    internal QueryNode? UniqueSource { get; init; }
    internal IField? SourceField { get; init; }
    internal Condition? NegatedCondition { get; init; }
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    internal Condition(SqlNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}
