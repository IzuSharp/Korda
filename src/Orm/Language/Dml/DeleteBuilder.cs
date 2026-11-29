namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Replaces the ordered DELETE USING sources.</summary>
    public static DeleteBuilder Using(this DeleteBuilder command, params TableLike[] tables)
    {
        ArgumentNullException.ThrowIfNull(command);
        var (sources, captured) = DmlValidator.Sources(tables, command.Captured);
        return new(((DeleteNode)command.Node) with { Using = sources }, captured);
    }

    /// <summary>Replaces the filter and clears any deliberate all-rows marker.</summary>
    public static DeleteBuilder Where(this DeleteBuilder command, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(predicate);
        return new(((DeleteNode)command.Node) with { Where = predicate.Node is NoConditionNode ? null : predicate.Node, AllowAllRows = false },
            ParameterValues.MergeCaptured(command.Captured, predicate.Captured));
    }

    /// <summary>Explicitly chooses all target rows and clears any prior predicate.</summary>
    public static DeleteBuilder AllRows(this DeleteBuilder command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new(((DeleteNode)command.Node) with { Where = null, AllowAllRows = true }, command.Captured);
    }
}
