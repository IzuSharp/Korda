using System.Collections.Immutable;

namespace Korda.Orm;

public sealed partial class InsertConflictOptions
{
    internal static InsertConflictOptions Inspect(InsertBuilder command)
    {
        var n = (InsertNode)command.Node;
        if (n.Conflict is not { } active) return new(command.OnAnyUniqueKey());
        var body = n with { Conflict = null };
        var v = MutationModel.Captures(body, command.Captured);
        if (active.Target.Predicate is { } index)
            v = ParameterValues.MergeCaptured(v, MutationModel.Captures(index, command.Captured));
        var arbiter = new ConflictBuilder(body, active.Target, v);
        var map = new InsertRecord([.. active.Assignments.Select(a => new Assignment(a, MutationModel.Captures(a.Value, command.Captured)))]);
        var predicate = active.UpdateWhere is { } where ? new Condition(where, MutationModel.Captures(where, command.Captured)) : null;
        return new(arbiter, active.Action, arbiter.BeginUpdate().Set(map), predicate);
    }

    /// <summary>Gets whether DO UPDATE is active.</summary>
    public bool GetOnDuplicateKeyUpdate() => action == ConflictAction.DoUpdate;
    /// <summary>Gets whether DO NOTHING is active.</summary>
    public bool GetOnDuplicateKeyIgnore() => action == ConflictAction.DoNothing;
    /// <summary>Gets the explicit arbiter fields in physical order.</summary>
    public ImmutableArray<MutationField> GetOnConflict() =>
        [.. arbiter.Target.Columns.Select(c => new MutationField(c, c.Type, ParameterValues.Empty))];

    /// <summary>Replaces the arbiter columns and preserves the pending conflict action.</summary>
    public InsertConflictOptions WithOnConflict(IEnumerable<MutationField> columns)
    {
        var target = MutationModel.ColumnNodes(arbiter.Node.Target, columns);
        var kind = target.IsEmpty ? ConflictTargetKind.AnyUniqueKey : ConflictTargetKind.Columns;
        if (target.IsEmpty && arbiter.Target.Predicate is not null)
            throw DmlValidator.Invalid("WithOnConflict", "An index predicate requires conflict columns.");
        var next = new ConflictBuilder(arbiter.Node, new(kind, target, null, arbiter.Target.Predicate), arbiter.Captured);
        return new(next, action, assignments.WithArbiter(next), predicate);
    }

    /// <summary>Gets the index predicate independently of the action WHERE clause.</summary>
    public Condition? GetOnConflictWhere() => arbiter.Target.Predicate is { } n ? new(n, MutationModel.Captures(n, arbiter.Captured)) : null;

    /// <summary>Replaces or clears the conflict target predicate.</summary>
    public InsertConflictOptions WithOnConflictWhere(Condition? condition)
    {
        if (condition is not null && arbiter.Target.Kind != ConflictTargetKind.Columns)
            throw DmlValidator.Invalid("WithOnConflictWhere", "An index predicate requires conflict columns.");
        var values = MutationModel.ReplaceInputs(arbiter.Node, arbiter.Captured, [condition?.Captured ?? ParameterValues.Empty]);
        var next = new ConflictBuilder(arbiter.Node, arbiter.Target with { Predicate = condition?.Node }, values);
        return new(next, action, assignments.WithArbiter(next), predicate);
    }

    /// <summary>Gets the ordered pending assignments, including a disabled but retained UPDATE.</summary>
    public ImmutableArray<MutationAssignment> GetUpdateSet() =>
        [.. assignments.Cells.Select(a => new MutationAssignment(a.Node, a.Captured))];

    /// <summary>Replaces the pending assignment map in the supplied order.</summary>
    public InsertConflictOptions WithUpdateSet(IEnumerable<MutationAssignment> values)
    {
        var cells = values.Select(v => v.Node is AssignmentNode n ? new Assignment(n, v.Captured) :
            throw DmlValidator.Invalid("WithUpdateSet", "Conflict updates require scalar targets.")).ToArray();
        return new(arbiter, action, arbiter.BeginUpdate().Set(new InsertRecord(cells)), predicate);
    }

    /// <summary>Gets the independent action predicate.</summary>
    public Condition? GetUpdateWhere() => predicate;
    /// <summary>Replaces or clears the action predicate.</summary>
    public InsertConflictOptions WithUpdateWhere(Condition? where) => new(arbiter, action, assignments, where);
}

public static partial class MutationModel
{
    /// <summary>Gets the original physical field from an excluded-row expression.</summary>
    public static Field<T> GetExcludedField<T>(this Field<T> field)
    {
        if (field.Node is not ExcludedNode x) throw DmlValidator.Invalid("ExcludedField", "Expected an excluded-row expression.");
        return new(field.Type, new ColumnNode(x.Target, x.Column, x.Type, x.ColumnConversionId), ParameterValues.Empty);
    }

    /// <summary>Replaces the underlying physical field of an excluded-row expression.</summary>
    public static Field<T> WithExcludedField<T>(this Field<T> field, Field<T> replacement)
    {
        _ = field.GetExcludedField();
        return Sql.Excluded(replacement);
    }

    internal static ImmutableArray<ColumnNode> ColumnNodes(TableNode target, IEnumerable<MutationField> columns)
    {
        var nodes = columns.Select(c => c.Node as ColumnNode ?? throw DmlValidator.Invalid("WithColumns", "Expected a physical column.")).ToImmutableArray();
        DmlValidator.CheckColumns(target, nodes, "WithColumns");
        return nodes;
    }
}
