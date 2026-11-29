using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A MERGE update or insert awaiting its first typed assignment.</summary>
public sealed class MergeAssignmentStep
{
    internal MergeExistingRow? Existing { get; }
    internal MergeNewRow? NewRow { get; }
    internal MergeAssignmentStep(MergeExistingRow row) => Existing = row;
    internal MergeAssignmentStep(MergeNewRow row) => NewRow = row;
}

/// <summary>A complete assignment action to which additional target columns can be appended.</summary>
public sealed class MergeAssigned : MergeBuilder
{
    internal MergeAssigned(MergeBuilder command) : base(command.Merge, command.Captured) { }
    internal MergeAssigned(MergeNode node, ParameterValues captured) : base(node, captured) { }
}

public static partial class MergeOperations
{
    /// <summary>Begins an UPDATE whose values are specified with typed SET calls.</summary>
    public static MergeAssignmentStep ThenUpdate(this MergeExistingRow row) => new(row);

    /// <summary>Begins an INSERT whose values are specified with typed SET calls.</summary>
    public static MergeAssignmentStep ThenInsert(this MergeNewRow row) => new(row);

    /// <summary>Begins an unconditional matched UPDATE.</summary>
    public static MergeAssignmentStep WhenMatchedThenUpdate(this MergeBuilder command) => command.WhenMatched().ThenUpdate();

    /// <summary>Deletes an unconditional matched row.</summary>
    public static MergeBuilder WhenMatchedThenDelete(this MergeBuilder command) => command.WhenMatched().ThenDelete();

    /// <summary>Begins an unconditional absent-target INSERT.</summary>
    public static MergeAssignmentStep WhenNotMatchedThenInsert(this MergeBuilder command) =>
        command.WhenNotMatchedByTarget().ThenInsert();

    /// <summary>Begins an absent-target INSERT with an explicit runtime column list.</summary>
    public static MergeInsertValuesN WhenNotMatchedThenInsert(this MergeBuilder command, params IField[] columns) =>
        command.WhenNotMatchedByTarget().ThenInsert(columns);

    /// <summary>Specifies an ordered group of assignments in one step.</summary>
    public static MergeAssigned Set(this MergeAssignmentStep step, params Assignment[] assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        if (assignments.Length == 0) throw DmlValidator.Invalid("MergeSet", "A nonempty list of assignments is required.");
        if (step.Existing is { } row) return new(row.ThenUpdate(assignments));
        var insert = step.NewRow!;
        var values = ParameterValues.Empty;
        var columns = ImmutableArray.CreateBuilder<ColumnNode>(assignments.Length);
        var expressions = ImmutableArray.CreateBuilder<SqlNode>(assignments.Length);
        foreach (var assignment in assignments)
        {
            ArgumentNullException.ThrowIfNull(assignment);
            columns.Add(assignment.Node.Target);
            expressions.Add(assignment.Node.Value);
            values = ParameterValues.MergeCaptured(values, assignment.Captured);
        }
        var target = columns.MoveToImmutable();
        var action = SqlSemanticBuilder.MergeInsertRow(target, expressions.MoveToImmutable(),
            target.Select(c => c.Type).ToImmutableArray(), insert.Identity, insert.Override);
        return new(Append(insert.Command, MergeMatchKind.NotMatchedByTarget, insert.Predicate, action, values));
    }

    /// <summary>Appends typed assignments to the current action.</summary>
    public static MergeAssigned Set(this MergeAssigned command, params Assignment[] assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        var node = command.Merge;
        var clause = node.Clauses[^1];
        var values = command.Captured;
        var action = clause.Action;
        foreach (var assignment in assignments)
        {
            ArgumentNullException.ThrowIfNull(assignment);
            action = action switch
            {
                MergeUpdate update => update with { Assignments = update.Assignments.Add(assignment.Node) },
                MergeInsert insert => insert with { Columns = insert.Columns.Add(assignment.Node.Target), Values = insert.Values.Add(assignment.Node.Value) },
                _ => throw DmlValidator.Invalid("MergeSet", "Only an UPDATE or INSERT accepts assignments.")
            };
            values = ParameterValues.MergeCaptured(values, assignment.Captured);
        }
        var replacement = clause with { Action = action };
        SqlSemanticBuilder.CheckMergeAction(node.Target, replacement);
        return new(node with { Clauses = node.Clauses.SetItem(node.Clauses.Length - 1, replacement) }, values);
    }

    /// <summary>Sets one typed column in the current MERGE action.</summary>
    public static MergeAssigned Set<T>(this MergeAssignmentStep step, Field<T> column, T value) =>
        step.Set(Sql.Set(column, value));

    /// <summary>Sets one typed column in the current MERGE action.</summary>
    public static MergeAssigned Set<T>(this MergeAssignmentStep step, Field<T> column, Field<T> value) =>
        step.Set(Sql.Set(column, value));

    /// <summary>Sets one typed column in the current MERGE action.</summary>
    public static MergeAssigned Set<T>(this MergeAssignmentStep step, Field<T> column, Param<T> value) =>
        step.Set(Sql.Set(column, value));

    /// <summary>Assigns a typed SQL NULL to a nullable target.</summary>
    public static MergeAssigned SetNull<T>(this MergeAssignmentStep step, Field<T> column) =>
        step.Set(MergeNull(column));

    /// <summary>Sets one typed column in the current MERGE action.</summary>
    public static MergeAssigned Set<T>(this MergeAssigned step, Field<T> column, T value) =>
        step.Set(Sql.Set(column, value));

    /// <summary>Sets one typed column in the current MERGE action.</summary>
    public static MergeAssigned Set<T>(this MergeAssigned step, Field<T> column, Field<T> value) =>
        step.Set(Sql.Set(column, value));

    /// <summary>Sets one typed column in the current MERGE action.</summary>
    public static MergeAssigned Set<T>(this MergeAssigned step, Field<T> column, Param<T> value) =>
        step.Set(Sql.Set(column, value));

    /// <summary>Assigns a typed SQL NULL to a nullable target.</summary>
    public static MergeAssigned SetNull<T>(this MergeAssigned step, Field<T> column) =>
        step.Set(MergeNull(column));

    /// <summary>Assigns the single projected value or SQL NULL when the query is empty.</summary>
    public static MergeAssigned Set<T>(this MergeAssignmentStep step, Field<T?> column, Query<T> value) where T : struct =>
        step.Set(Sql.Set(column, Sql.Scalar(value)));

    /// <summary>Assigns the single projected value or SQL NULL when the query is empty.</summary>
    public static MergeAssigned Set<T>(this MergeAssignmentStep step, Field<T?> column, Query<T?> value) where T : struct =>
        step.Set(Sql.Set(column, Sql.Scalar(value)));

    /// <summary>Assigns the single projected value or SQL NULL when the query is empty.</summary>
    public static MergeAssigned SetReference<T>(this MergeAssignmentStep step, Field<T?> column, Query<T> value) where T : class =>
        step.Set(Sql.Set(column, Sql.ScalarReference(value)));

    /// <summary>Assigns the single projected value or SQL NULL when the query is empty.</summary>
    public static MergeAssigned Set<T>(this MergeAssigned step, Field<T?> column, Query<T> value) where T : struct =>
        step.Set(Sql.Set(column, Sql.Scalar(value)));

    /// <summary>Assigns the single projected value or SQL NULL when the query is empty.</summary>
    public static MergeAssigned Set<T>(this MergeAssigned step, Field<T?> column, Query<T?> value) where T : struct =>
        step.Set(Sql.Set(column, Sql.Scalar(value)));

    /// <summary>Assigns the single projected value or SQL NULL when the query is empty.</summary>
    public static MergeAssigned SetReference<T>(this MergeAssigned step, Field<T?> column, Query<T> value) where T : class =>
        step.Set(Sql.Set(column, Sql.ScalarReference(value)));

    /// <summary>Assigns the explicitly supplied physical columns in dictionary enumeration order.</summary>
    public static MergeAssigned Set(this MergeAssignmentStep step, IReadOnlyDictionary<IField, object?> values) =>
        step.Set(MapAssignments(values));

    /// <summary>Appends the explicitly supplied physical columns in dictionary enumeration order.</summary>
    public static MergeAssigned Set(this MergeAssigned command, IReadOnlyDictionary<IField, object?> values) =>
        command.Set(MapAssignments(values));

    private static Assignment[] MapAssignments(IReadOnlyDictionary<IField, object?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var assignments = new List<Assignment>(values.Count);
        foreach (var (field, input) in values)
        {
            var column = DmlValidator.Column(field, "MergeSet");
            var value = MergeInputRows.CaptureValue(field, input);
            var payload = QueryProjection.Payload(value);
            assignments.Add(new(SqlSemanticBuilder.AssignColumn(column, payload.Node, value.TypeDescriptor), payload.Captured));
        }
        return assignments.ToArray();
    }

    private static Assignment MergeNull<T>(Field<T> column)
    {
        if (column.TypeDescriptor.Nullability != SqlNullability.Nullable)
            throw DmlValidator.Invalid("SetNull", "An explicit SQL NULL requires a nullable target.");
        return Sql.Set(column, new Field<T>(column.Type, SqlSemanticBuilder.Literal(new TypedLiteral.NullValue(),
            column.TypeDescriptor), ParameterValues.Empty));
    }
}
