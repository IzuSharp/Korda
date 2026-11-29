namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Assigns an ordered set of columns from a row with a checked runtime degree.</summary>
    public static UpdateBuilder Set(this UpdateBuilder command, RowExpressionN columns, RowExpressionN values) =>
        SetRow(command, columns.Node, values.Node, values.Captured);

    /// <summary>Assigns an ordered set of columns from a single evaluation of a checked query.</summary>
    public static UpdateBuilder Set<T>(this UpdateBuilder command, RowExpressionN columns, Query<T> query) =>
        SetRowQuery(command, columns.Node, query);

    private static UpdateBuilder SetRow(UpdateBuilder command, RowValueNode columns, RowValueNode values,
        ParameterValues captured)
    {
        if (columns.Items.Length != values.Items.Length)
            throw DmlValidator.Invalid("Set", "The target and source rows must have the same degree.");
        for (int i = 0; i < columns.Items.Length; i++)
            RequireInput(columns, i, values.Types[i], values.ConversionIds[i]);
        return AddRow(command, columns, values, captured);
    }

    private static UpdateBuilder SetRowQuery<T>(UpdateBuilder command, RowValueNode columns, Query<T> query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var shape = query.Projection.Shape;
        SqlSemanticBuilder.RequireFlat(shape, columns.Items.Length);
        for (int i = 0; i < columns.Items.Length; i++)
            RequireInput(columns, i, shape.Columns[i].Type, shape.Columns[i].ConversionId);
        return AddRow(command, columns, query.Node, query.Captured);
    }

    private static void RequireInput(RowValueNode columns, int index, SqlTypeDescriptor type, string? conversion)
    {
        SqlSemanticBuilder.RequireMatch(columns.Types[index], type, $"Update.Set[{index}].Type");
        if (columns.ConversionIds[index] != conversion)
            throw SqlSemanticBuilder.TypeMismatch($"Update.Set[{index}].ConversionId");
    }

    private static UpdateBuilder AddRow(UpdateBuilder command, RowValueNode columns, SqlNode value, ParameterValues captured)
    {
        ArgumentNullException.ThrowIfNull(command);
        var updated = SqlSemanticBuilder.AppendAssignment((UpdateNode)command.Node, new RowAssignmentNode(columns, value));
        return new(updated, ParameterValues.MergeCaptured(command.Captured, captured));
    }
}
