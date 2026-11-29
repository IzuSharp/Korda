using System.Collections.Immutable;

namespace Korda.Orm;

internal interface IRowPayload
{
    RowValueNode Node { get; }
    ParameterValues Captured { get; }
}

/// <summary>A typed row expression of degree 1.</summary>
public sealed class RowExpression<T1> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(1), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 2.</summary>
public sealed class RowExpression<T1, T2> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(2), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 3.</summary>
public sealed class RowExpression<T1, T2, T3> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(3), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 4.</summary>
public sealed class RowExpression<T1, T2, T3, T4> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(4), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 5.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(5), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 6.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(6), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 7.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(7), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 8.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(8), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 9.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(9), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 10.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(10), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 11.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(11), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 12.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(12), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 13.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(13), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 14.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(14), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 15.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(15), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 16.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(16), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 17.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(17), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 18.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(18), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 19.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(19), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 20.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(20), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 21.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(21), captured, Frozen.Copy(fields));
}

/// <summary>A typed row expression of degree 22.</summary>
public sealed class RowExpression<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, T17, T18, T19, T20, T21, T22> : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }
    internal ImmutableArray<IField> Fields { get; }

    internal RowExpression(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) =>
        (Node, Captured, Fields) = (node.RequireDegree(22), captured, Frozen.Copy(fields));
}

/// <summary>A row with explicit runtime degree and ordered component descriptors.</summary>
public sealed class RowExpressionN : IFieldOrRow, IRowPayload
{
    RowValueNode IRowPayload.Node => Node;
    ParameterValues IRowPayload.Captured => Captured;
    /// <summary>The number of fields in this row expression.</summary>
    public int Degree => Types.Length;
    /// <summary>The SQL descriptors in component order.</summary>
    public ImmutableArray<SqlTypeDescriptor> Types => Node.Types;
    internal RowValueNode Node { get; }
    internal ParameterValues Captured { get; }

    internal ImmutableArray<IField> Fields { get; }

    internal RowExpressionN(RowValueNode node, ParameterValues captured, ImmutableArray<IField> fields) : this(node, captured)
    {
        Fields = Frozen.Copy(fields);
        if (Fields.Length != Degree || Fields.Where((f,i) => f is not IFieldPayload p ||
                f.TypeDescriptor != node.Types[i] || p.Node != node.Items[i]).Any())
            throw Diagnostics.Argument("KORM-QUERY-002", nameof(fields), "Row handles must match each ordered SQL component.");
    }

    internal RowExpressionN(RowValueNode node, ParameterValues captured) =>
        (Node, Captured) = (node.RequireDegree(), captured);
}
