namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Appends the touched target columns in their declared order.</summary>
    public static UpdateBuilder Set(this UpdateBuilder command, params Assignment[] assignments)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(assignments);
        foreach (var assignment in assignments)
        {
            ArgumentNullException.ThrowIfNull(assignment);
            command = AddAssignment(command, assignment);
        }
        return command;
    }

    /// <summary>Assigns explicitly named target fields in their enumeration order.</summary>
    public static UpdateBuilder Set(this UpdateBuilder command, IReadOnlyDictionary<IField, object?> values) =>
        command.Set(MutationAssignments.Map(values));

    /// <summary>Assigns SQL NULL to a nullable target.</summary>
    public static UpdateBuilder SetNull<T>(this UpdateBuilder command, Field<T> column) =>
        AddAssignment(command, MutationAssignments.Null(column));

    /// <summary>Assigns a scalar query to a nullable value column, including SQL NULL for an empty result.</summary>
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T?> column, Query<T> query) where T : struct =>
        command.Set(column, Sql.Scalar(query));

    /// <summary>Assigns a nullable scalar query to a matching target column.</summary>
    public static UpdateBuilder Set<T>(this UpdateBuilder command, Field<T?> column, Query<T?> query) where T : struct =>
        command.Set(column, Sql.Scalar(query));

    /// <summary>Assigns a scalar query with a reference carrier, including SQL NULL for an empty result.</summary>
    public static UpdateBuilder SetReference<T>(this UpdateBuilder command, Field<T?> column, Query<T> query) where T : class =>
        command.Set(column, Sql.ScalarReference(query));
}

internal static class MutationAssignments
{
    internal static Assignment[] Map(IReadOnlyDictionary<IField, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var assignments = new List<Assignment>(values.Count);
        foreach (var (field, input) in values)
        {
            var column = DmlValidator.Column(field, "Set");
            var value = MergeInputRows.CaptureValue(field, input);
            var payload = QueryProjection.Payload(value);
            assignments.Add(new(SqlSemanticBuilder.AssignColumn(column, payload.Node, value.TypeDescriptor), payload.Captured));
        }
        return assignments.ToArray();
    }

    internal static Assignment Null(IField column)
    {
        if (column.TypeDescriptor.Nullability != SqlNullability.Nullable)
            throw DmlValidator.Invalid("SetNull", "An explicit SQL NULL requires a nullable target.");
        var target = DmlValidator.Column(column, nameof(Sql.Set));
        var nil = SqlSemanticBuilder.Literal(new TypedLiteral.NullValue(), column.TypeDescriptor);
        return new(SqlSemanticBuilder.AssignColumn(target, nil, column.TypeDescriptor), ParameterValues.Empty);
    }
}
