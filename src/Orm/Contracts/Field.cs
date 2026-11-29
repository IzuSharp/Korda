namespace Korda.Orm;

/// <summary>A SQL field or row expression accepted as a grouping element.</summary>
public interface IFieldOrRow { }

/// <summary>A field or structural grouping item in a GROUP BY clause.</summary>
public interface IGroupField { }

/// <summary>A SQL field whose type remains available in a variable-degree projection.</summary>
public interface IField : IFieldOrRow, IGroupField
{
    /// <summary>The SQL descriptor of the expression.</summary>
    SqlTypeDescriptor TypeDescriptor { get; }
}

internal interface IFieldPayload
{
    SqlNode Node { get; }
    ParameterValues Captured { get; }
}

/// <summary>A typed SQL expression with its frozen captured parameter values.</summary>
public sealed class Field<T> : IField, IFieldPayload
{
    /// <summary>The declared SQL type of the value.</summary>
    public SqlType<T> Type { get; }
    /// <summary>The SQL descriptor of the expression.</summary>
    public SqlTypeDescriptor TypeDescriptor => Type.Descriptor;
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }
    SqlNode IFieldPayload.Node => Node;
    ParameterValues IFieldPayload.Captured => Captured;

    internal Field(SqlType<T> type, SqlNode node, ParameterValues captured) =>
        (Type, Node, Captured) = (type, node, captured);
}
