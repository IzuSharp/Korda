namespace Korda.Orm;

/// <summary>A SQL condition that can evaluate to true, false or unknown.</summary>
public sealed class Condition
{
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    internal Condition(SqlNode node, ParameterValues captured) => (Node, Captured) = (node, captured);
}
