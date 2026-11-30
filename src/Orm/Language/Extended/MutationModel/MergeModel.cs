using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A single existing-row or absent-target action from the ordered MERGE statement.</summary>
public sealed class MergeModelAction
{
    internal MergeClause Clause { get; }
    internal TableNode Target { get; }
    internal ParameterValues Captured { get; }

    internal MergeModelAction(TableNode target, MergeClause clause, ParameterValues values)
    {
        (Target, Clause) = (target, clause);
        var captured = ParameterValues.Empty;
        foreach (var expression in Expressions(clause))
            captured = ParameterValues.MergeCaptured(captured, MutationModel.Captures(expression, values));
        Captured = captured;
    }

    private static IEnumerable<SqlNode> Expressions(MergeClause clause)
    {
        if (clause.Condition is not null) yield return clause.Condition;
        foreach (var n in DmlValidator.MergeValues(clause)) yield return n;
    }

    private MergeModelAction ReplaceAction(MergeAction action, IEnumerable<ParameterValues> captures)
    {
        var kept = Clause.Condition is { } n ? MutationModel.Captures(n, Captured) : ParameterValues.Empty;
        foreach (var input in captures) kept = ParameterValues.MergeCaptured(kept, input);
        return new(Target, Clause with { Action = action }, kept);
    }

    /// <summary>Gets the action's match predicate.</summary>
    public Condition? GetWhere() => Clause.Condition is { } n ? new(n, MutationModel.Captures(n, Captured)) : null;
    /// <summary>Replaces or clears the action predicate.</summary>
    public MergeModelAction WithWhere(Condition? predicate)
    {
        var kept = new MergeModelAction(Target, Clause with { Condition = null }, Captured);
        return new(Target, kept.Clause with { Condition = predicate?.Node },
            ParameterValues.MergeCaptured(kept.Captured, predicate?.Captured ?? ParameterValues.Empty));
    }

    /// <summary>Gets whether the action deletes its target.</summary>
    public bool GetDelete() => Clause.Action is MergeDelete;
    /// <summary>Chooses DELETE or starts a new empty UPDATE to populate through WithUpdateSet.</summary>
    public MergeModelAction WithDelete(bool delete)
    {
        Existing();
        return ReplaceAction(delete ? new MergeDelete() : new MergeUpdate([]), []);
    }

    /// <summary>Gets the update assignments in physical order.</summary>
    public ImmutableArray<MutationAssignment> GetUpdateSet() => Clause.Action is MergeUpdate u
        ? [.. u.Assignments.Select(a => new MutationAssignment(a, Captured))] : [];

    /// <summary>Sets the update assignments and clears the DELETE action.</summary>
    public MergeModelAction WithUpdateSet(IEnumerable<MutationAssignment> assignments)
    {
        Existing();
        var frozen = assignments.ToImmutableArray();
        var nodes = frozen.Select(a => a.Node as AssignmentNode ??
            throw DmlValidator.Invalid("MergeUpdateSet", "MERGE requires scalar target assignments.")).ToImmutableArray();
        DmlValidator.Assignments(Target, nodes, "MergeUpdateSet");
        return ReplaceAction(new MergeUpdate(nodes), frozen.Select(a => a.Captured));
    }

    private void Existing()
    {
        if (Clause.Match == MergeMatchKind.NotMatchedByTarget)
            throw DmlValidator.Invalid("MergeMatch", "An absent target cannot be updated or deleted.");
    }
    private MergeInsert Insert() => Clause.Action as MergeInsert ??
        throw DmlValidator.Invalid("MergeInsert", "Expected an absent-target INSERT action.");

    /// <summary>Gets the target columns of the absent-target INSERT action.</summary>
    public ImmutableArray<MutationField> GetColumns() =>
        [.. Insert().Columns.Select(c => new MutationField(c, c.Type, ParameterValues.Empty))];

    /// <summary>Changes the input columns, matching existing expressions by original column identity.</summary>
    public MergeModelAction WithColumns(IEnumerable<MutationField> fields)
    {
        var insert = Insert();
        var columns = MutationModel.ColumnNodes(Target, fields);
        var row = insert.DefaultValues || insert.Values.IsEmpty ? [] : MutationModel.ReorderRow(insert.Columns, insert.Values, columns);
        var action = insert with { Columns = columns, Values = row, DefaultValues = columns.IsEmpty && insert.DefaultValues };
        return ReplaceAction(action, row.Select(n => MutationModel.Captures(n, Captured)));
    }

    /// <summary>Gets the explicit input row of an absent-target INSERT.</summary>
    public ImmutableArray<MutationRow> GetValues()
    {
        var insert = Insert();
        return insert.DefaultValues || insert.Values.IsEmpty ? [] : [MutationModel.ModelRow(insert.Columns, insert.Values, Captured)];
    }

    /// <summary>Replaces the explicit row of the absent-target INSERT.</summary>
    public MergeModelAction WithValues(IEnumerable<MutationRow> rows)
    {
        var insert = Insert();
        var frozen = rows.ToImmutableArray();
        if (frozen.Length > 1) throw DmlValidator.Invalid("MergeValues", "A single MERGE action admits at most one row.");
        var values = frozen.IsEmpty ? [] : MutationModel.InputRow(insert.Columns, frozen[0]);
        return ReplaceAction(insert with { Values = values, DefaultValues = frozen.IsEmpty && insert.Columns.IsEmpty },
            frozen.SelectMany(row => row.Fields).Select(f => f.Captured));
    }
}

public static partial class MutationModel
{
    /// <summary>Gets the MERGE source with its lexical relation identity.</summary>
    public static TableLike GetUsing(this MergeBuilder command) => ModelSource(command.Merge.Source, command.Captured);
    /// <summary>Replaces the MERGE source and its captured inputs.</summary>
    public static MergeBuilder WithUsing(this MergeBuilder command, TableLike source)
    {
        var n = command.Merge;
        var kept = n with { Source = n.Target };
        return new(n with { Source = source.Node }, ReplaceInputs(kept, command.Captured, [source.Captured]));
    }
    /// <summary>Gets the join predicate.</summary>
    public static Condition GetOn(this MergeBuilder command) => Predicate(command.Merge.On, command.Captured)!;
    /// <summary>Replaces the MERGE join predicate.</summary>
    public static MergeBuilder WithOn(this MergeBuilder command, Condition condition)
    {
        var kept = command.Merge with { On = SqlSemanticBuilder.Truth(true) };
        return new(kept with { On = condition.Node }, ReplaceInputs(kept, command.Captured, [condition.Captured]));
    }

    private static ImmutableArray<MergeModelAction> Actions(MergeBuilder cmd, MergeMatchKind kind) =>
        [.. cmd.Merge.Clauses.Where(c => c.Match == kind).Select(c => new MergeModelAction(cmd.Merge.Target, c, cmd.Captured))];

    private static MergeBuilder ReplaceActions(MergeBuilder cmd, MergeMatchKind kind, IEnumerable<MergeModelAction> replacement)
    {
        var frozen = replacement.ToImmutableArray();
        if (frozen.Any(a => a.Target.Relation != cmd.Merge.Target.Relation || a.Clause.Match != kind))
            throw DmlValidator.Invalid("MergeClauses", "Replacement actions must have the same match kind and target relation.");
        var kept = cmd.Merge with { Clauses = [.. cmd.Merge.Clauses.Where(c => c.Match != kind)] };
        var clauses = ImmutableArray.CreateBuilder<MergeClause>();
        int i = 0;
        // Preserve the global positions of the other match kinds. Surplus replacements follow the last old slot.
        int last = -1;
        for (int at = 0; at < cmd.Merge.Clauses.Length; at++)
            if (cmd.Merge.Clauses[at].Match == kind) last = at;
        for (int at = 0; at < cmd.Merge.Clauses.Length; at++)
        {
            var old = cmd.Merge.Clauses[at];
            if (old.Match != kind) clauses.Add(old);
            else if (i < frozen.Length) clauses.Add(frozen[i++].Clause);
            if (at == last)
                while (i < frozen.Length) clauses.Add(frozen[i++].Clause);
        }
        while (i < frozen.Length) clauses.Add(frozen[i++].Clause);
        var updated = kept with { Clauses = [] };
        foreach (var clause in clauses) updated = SqlSemanticBuilder.AppendMergeClause(updated, clause);
        return new(updated, ReplaceInputs(kept, cmd.Captured, frozen.Select(a => a.Captured)));
    }

    /// <summary>Gets the matched actions in their original order.</summary>
    public static ImmutableArray<MergeModelAction> GetWhenMatched(this MergeBuilder cmd) => Actions(cmd, MergeMatchKind.Matched);
    /// <summary>Replaces the matched actions while retaining the order of the other match categories.</summary>
    public static MergeBuilder WithWhenMatched(this MergeBuilder cmd, IEnumerable<MergeModelAction> clauses) =>
        ReplaceActions(cmd, MergeMatchKind.Matched, clauses);
    /// <summary>Gets the absent-target actions in their original order.</summary>
    public static ImmutableArray<MergeModelAction> GetWhenNotMatched(this MergeBuilder cmd) => Actions(cmd, MergeMatchKind.NotMatchedByTarget);
    /// <summary>Replaces the absent-target actions.</summary>
    public static MergeBuilder WithWhenNotMatched(this MergeBuilder cmd, IEnumerable<MergeModelAction> clauses) =>
        ReplaceActions(cmd, MergeMatchKind.NotMatchedByTarget, clauses);
    /// <summary>Gets the absent-source actions in their original order.</summary>
    public static ImmutableArray<MergeModelAction> GetWhenNotMatchedBySource(this MergeBuilder cmd) => Actions(cmd, MergeMatchKind.NotMatchedBySource);
    /// <summary>Replaces the absent-source actions.</summary>
    public static MergeBuilder WithWhenNotMatchedBySource(this MergeBuilder cmd, IEnumerable<MergeModelAction> clauses) =>
        ReplaceActions(cmd, MergeMatchKind.NotMatchedBySource, clauses);
}
