using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class DmlOperations
{
    /// <summary>Chooses the ordered target columns for an INSERT conflict clause.</summary>
    public static ConflictBuilder OnConflict(this InsertBuilder command, params IField[] columns)
    {
        var insert = StartConflict(command);
        var targets = DmlValidator.Columns(insert.Target, columns, nameof(OnConflict));
        if (targets.IsEmpty)
            throw DmlValidator.Invalid(nameof(OnConflict), "A column conflict target requires at least one column.");
        return new(insert, new(ConflictTargetKind.Columns, targets, null, null), command.Captured);
    }

    /// <summary>Chooses a single named unique constraint.</summary>
    public static ConflictBuilder OnConflictConstraint(this InsertBuilder command, SqlName constraint)
    {
        var insert = StartConflict(command);
        ArgumentNullException.ThrowIfNull(constraint);
        if (constraint.Segments.Length != 1)
            throw DmlValidator.Invalid(nameof(OnConflictConstraint), "A constraint name must have one segment.");
        return new(insert, new(ConflictTargetKind.Constraint, [], constraint, null), command.Captured);
    }

    /// <summary>Explicitly admits a conflict with any unique key.</summary>
    public static ConflictBuilder OnAnyUniqueKey(this InsertBuilder command) =>
        new(StartConflict(command), new(ConflictTargetKind.AnyUniqueKey, [], null, null), command.Captured);

    private static InsertNode StartConflict(InsertBuilder command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var node = (InsertNode)command.Node;
        if (node.Conflict is not null)
            throw DmlValidator.Invalid("OnConflict", "This INSERT already has a conflict clause.");
        return node;
    }

    /// <summary>Specifies the index predicate for a column conflict target.</summary>
    public static ConflictBuilder TargetWhere(this ConflictBuilder conflict, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        ArgumentNullException.ThrowIfNull(predicate);
        if (conflict.Target.Kind != ConflictTargetKind.Columns)
            throw DmlValidator.Invalid(nameof(TargetWhere), "Only a column target accepts an index predicate.");
        return new(conflict.Node, conflict.Target with { Predicate = predicate.Node },
            ParameterValues.MergeCaptured(conflict.Captured, predicate.Captured));
    }

    /// <summary>Leaves a conflicting row unchanged.</summary>
    public static InsertBuilder DoNothing(this ConflictBuilder conflict)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        var clause = new ConflictNode(conflict.Target, ConflictAction.DoNothing, [], null);
        return new(conflict.Node with { Conflict = clause }, conflict.Captured);
    }

    /// <summary>Updates a conflicting row in the supplied assignment order.</summary>
    public static InsertBuilder DoUpdate(this ConflictBuilder conflict, params Assignment[] assignments)
    {
        ArgumentNullException.ThrowIfNull(conflict);
        ArgumentNullException.ThrowIfNull(assignments);
        if (assignments.Length == 0)
            throw DmlValidator.Invalid(nameof(DoUpdate), "A conflict update requires assignments.");
        var captured = conflict.Captured;
        var nodes = ImmutableArray.CreateBuilder<AssignmentNode>(assignments.Length);
        foreach (var assignment in assignments)
        {
            ArgumentNullException.ThrowIfNull(assignment);
            nodes.Add(assignment.Node);
            captured = ParameterValues.MergeCaptured(captured, assignment.Captured);
        }
        var ordered = nodes.MoveToImmutable();
        DmlValidator.Assignments(conflict.Node.Target, ordered, nameof(DoUpdate));
        var clause = new ConflictNode(conflict.Target, ConflictAction.DoUpdate, ordered, null);
        return new(conflict.Node with { Conflict = clause }, captured);
    }

    /// <summary>Filters the UPDATE action independently of the conflict target predicate.</summary>
    public static InsertBuilder ConflictUpdateWhere(this InsertBuilder command, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(predicate);
        var node = (InsertNode)command.Node;
        if (node.Conflict is not { Action: ConflictAction.DoUpdate } conflict)
            throw DmlValidator.Invalid(nameof(ConflictUpdateWhere), "An update predicate requires a conflict update.");
        return new(node with { Conflict = conflict with { UpdateWhere = predicate.Node } },
            ParameterValues.MergeCaptured(command.Captured, predicate.Captured));
    }
}
