namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Appends one typed assignment reading the original row.</summary>
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T> column, Field<T> value) =>
        AddAssignment(command, Sql.Set(column, value));

    /// <summary>Appends one assignment referencing a caller-owned parameter.</summary>
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T> column, Param<T> value) =>
        AddAssignment(command, Sql.Set(column, value));

    /// <summary>Appends one assignment with a snapshot of the supplied value.</summary>
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T> column, T value) =>
        AddAssignment(command, Sql.Set(column, value));

    private static UpdateBuilder AddAssignment(UpdateBuilder command, Assignment assignment)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (UpdateNode)command.Node;
        var ordered = node.Assignments.Add(assignment.Node);
        DmlValidator.Assignments(node.Target, ordered, nameof(Set));
        return new(node with { Assignments = ordered }, ParameterValues.MergeCaptured(command.Captured, assignment.Captured));
    }

    /// <summary>Replaces the ordered UPDATE FROM sources.</summary>
    public static UpdateBuilder From(this UpdateBuilder command, params TableLike[] tables)
    {
        ArgumentNullException.ThrowIfNull(command);
        var (sources, captured) = DmlValidator.Sources(tables, command.Captured);
        return new(((UpdateNode)command.Node) with { From = sources }, captured);
    }

    /// <summary>Replaces the filter and clears any deliberate all-rows marker.</summary>
    public static UpdateBuilder Where(this UpdateBuilder command, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(predicate);
        return new(((UpdateNode)command.Node) with { Where = predicate.Node, AllowAllRows = false },
            ParameterValues.MergeCaptured(command.Captured, predicate.Captured));
    }

    /// <summary>Explicitly chooses all target rows and clears any prior predicate.</summary>
    public static UpdateBuilder AllRows(this UpdateBuilder command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new(((UpdateNode)command.Node) with { Where = null, AllowAllRows = true }, command.Captured);
    }
}
