
namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Declares the exact result shape of a native returning mutation.</summary>
    public static ReturningMutation<T> Returning<T>(this Mutation command, Projection<T> projection)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(projection);
        var result = new ReturningProjectionNode(DmlValidator.Target(command.Node).Relation, QueryProjection.Items(projection));
        DmlNode returning = command.Node switch
        {
            InsertNode insert => insert with { Returning = result },
            UpdateNode update => update with { Returning = result },
            DeleteNode delete => delete with { Returning = result },
            _ => throw DmlValidator.Invalid(nameof(Returning), "Unexpected mutation type.")
        };
        return new(returning, ParameterValues.MergeCaptured(command.Captured, projection.Captured), projection);
    }

    /// <summary>Appends ordered CTE definitions to an INSERT.</summary>
    public static InsertBuilder With(this InsertBuilder command, params Cte[] definitions)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (InsertNode)command.Node;
        var (nodes, captured) = SqlSemanticBuilder.AppendCtes(node.Ctes, command.Captured, definitions);
        return new(node with { Ctes = nodes }, captured);
    }

    /// <summary>Appends ordered CTE definitions to an UPDATE.</summary>
    public static UpdateBuilder With(this UpdateBuilder command, params Cte[] definitions)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (UpdateNode)command.Node;
        var (nodes, captured) = SqlSemanticBuilder.AppendCtes(node.Ctes, command.Captured, definitions);
        return new(node with { Ctes = nodes }, captured);
    }

    /// <summary>Appends ordered CTE definitions to a DELETE.</summary>
    public static DeleteBuilder With(this DeleteBuilder command, params Cte[] definitions)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (DeleteNode)command.Node;
        var (nodes, captured) = SqlSemanticBuilder.AppendCtes(node.Ctes, command.Captured, definitions);
        return new(node with { Ctes = nodes }, captured);
    }

    /// <summary>Appends ordered CTE definitions while preserving the returning shape.</summary>
    public static ReturningMutation<T> With<T>(this ReturningMutation<T> command, params Cte[] definitions)
    {
        ArgumentNullException.ThrowIfNull(command);
        var (ctes, captured) = SqlSemanticBuilder.AppendCtes(DmlValidator.Ctes(command.Node), command.Captured, definitions);
        DmlNode with = command.Node switch
        {
            InsertNode insert => insert with { Ctes = ctes },
            UpdateNode update => update with { Ctes = ctes },
            DeleteNode delete => delete with { Ctes = ctes },
            _ => throw DmlValidator.Invalid(nameof(With), "Unexpected mutation type.")
        };
        return new(with, captured, command.Projection);
    }
}
