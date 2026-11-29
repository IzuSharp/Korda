using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Builds the ordered candidate actions of a single native MERGE statement.</summary>
public static partial class MergeOperations
{
    /// <summary>Chooses an action for a candidate with both a target and source row.</summary>
    public static MergeExistingRow WhenMatched(this MergeBuilder command, Condition? predicate = null) =>
        new(command, MergeMatchKind.Matched, predicate);

    /// <summary>Chooses an action for a target row without a matching source.</summary>
    public static MergeExistingRow WhenNotMatchedBySource(this MergeBuilder command, Condition? predicate = null) =>
        new(command, MergeMatchKind.NotMatchedBySource, predicate);

    /// <summary>Chooses an action for a source row without a matching target.</summary>
    public static MergeNewRow WhenNotMatchedByTarget(this MergeBuilder command, Condition? predicate = null) =>
        new(command, predicate);

    /// <summary>Uses native UPDATE with typed assignments in declaration order.</summary>
    public static MergeBuilder ThenUpdate(this MergeExistingRow row, params Assignment[] assignments)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(assignments);
        var nodes = ImmutableArray.CreateBuilder<AssignmentNode>(assignments.Length);
        var values = ParameterValues.Empty;
        foreach (var assignment in assignments)
        {
            ArgumentNullException.ThrowIfNull(assignment);
            nodes.Add(assignment.Node);
            values = ParameterValues.MergeCaptured(values, assignment.Captured);
        }
        return Append(row.Command, row.Match, row.Predicate, new MergeUpdate(nodes.MoveToImmutable()), values);
    }

    /// <summary>Deletes the target row when this clause is the first qualifying action.</summary>
    public static MergeBuilder ThenDelete(this MergeExistingRow row) =>
        Append(row.Command, row.Match, row.Predicate, new MergeDelete(), ParameterValues.Empty);

    /// <summary>Performs no action for this candidate.</summary>
    public static MergeBuilder ThenDoNothing(this MergeExistingRow row) =>
        Append(row.Command, row.Match, row.Predicate, new MergeDoNothing(), ParameterValues.Empty);

    /// <summary>Performs no action for this absent-target candidate.</summary>
    public static MergeBuilder ThenDoNothing(this MergeNewRow row) =>
        Append(row.Command, MergeMatchKind.NotMatchedByTarget, row.Predicate, new MergeDoNothing(), ParameterValues.Empty);

    /// <summary>Declares the target identity column and retains the explicit identity value in this INSERT.</summary>
    public static MergeNewRow OverridingSystemValue<T>(this MergeNewRow row, Field<T> identityColumn) =>
        Override(row, identityColumn, OverridingIdentity.SystemValue);

    /// <summary>Declares the target identity column and requests its generated value in this INSERT.</summary>
    public static MergeNewRow OverridingUserValue<T>(this MergeNewRow row, Field<T> identityColumn) =>
        Override(row, identityColumn, OverridingIdentity.UserValue);

    private static MergeNewRow Override(MergeNewRow row, IField identity, OverridingIdentity mode)
    {
        ArgumentNullException.ThrowIfNull(row);
        var column = DmlValidator.Columns(row.Command.Merge.Target, [identity], "MergeIdentity")[0];
        if (row.Identity is not null)
            throw DmlValidator.Invalid("MergeIdentity", "Only one identity override is permitted.");
        return new(row.Command, row.Predicate, column, mode);
    }

    /// <summary>Copies an ordered collection of target columns.</summary>
    public static MergeInsertValuesN ThenInsert(this MergeNewRow row, IEnumerable<IField> columns) =>
        row.ThenInsert(columns.ToArray());

    /// <summary>Copies the absent-target INSERT columns in declaration order.</summary>
    public static MergeInsertValuesN WhenNotMatchedThenInsert(this MergeBuilder command, IEnumerable<IField> columns) =>
        command.WhenNotMatchedByTarget().ThenInsert(columns);

    /// <summary>Chooses an explicit runtime-degree list of target columns.</summary>
    public static MergeInsertValuesN ThenInsert(this MergeNewRow row, params IField[] columns) => new(row, columns);

    /// <summary>Inserts the table's default row.</summary>
    public static MergeBuilder ThenInsertDefaultValues(this MergeNewRow row)
    {
        if (row.Override != OverridingIdentity.Default)
            throw DmlValidator.Invalid("MergeInsert", "Default values do not supply an identity to override.");
        return Append(row.Command, MergeMatchKind.NotMatchedByTarget, row.Predicate,
            new MergeInsert([], [], true, OverridingIdentity.Default), ParameterValues.Empty);
    }

    /// <summary>Validates and freezes the source expressions for one MERGE INSERT action.</summary>
    public static MergeBuilder Values(this MergeInsertValuesN state, params IField[] values) => InsertValues(state, values);

    private static MergeBuilder InsertValues(MergeInsertValues state, IField[] values)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(values);
        var captured = ParameterValues.Empty;
        var expressions = ImmutableArray.CreateBuilder<SqlNode>(values.Length);
        var types = ImmutableArray.CreateBuilder<SqlTypeDescriptor>(values.Length);
        foreach (var field in values)
        {
            var payload = QueryProjection.Payload(field);
            expressions.Add(payload.Node);
            types.Add(field.TypeDescriptor);
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        var row = state.Row;
        var action = SqlSemanticBuilder.MergeInsertRow(state.Targets, expressions.MoveToImmutable(), types.MoveToImmutable(),
            row.Identity, row.Override);
        return Append(row.Command, MergeMatchKind.NotMatchedByTarget, row.Predicate, action, captured);
    }

    /// <summary>Normalizes the legacy jOOQ deleteWhere adapter to a conditional DELETE before its associated UPDATE.</summary>
    public static MergeBuilder DeleteWhere(this MergeBuilder command, Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(predicate);
        var node = SqlSemanticBuilder.MergeDeleteWhere(command.Merge, predicate.Node);
        return new(node, ParameterValues.MergeCaptured(command.Captured, predicate.Captured));
    }

    /// <summary>Appends CTEs without moving their lexical scope.</summary>
    public static MergeBuilder With(this MergeBuilder command, params Cte[] definitions)
    {
        ArgumentNullException.ThrowIfNull(command);
        var (ctes, captured) = SqlSemanticBuilder.AppendCtes(command.Merge.Ctes, command.Captured, definitions);
        return new(command.Merge with { Ctes = ctes }, captured);
    }

    private static MergeBuilder Append(MergeBuilder command, MergeMatchKind match, Condition? predicate,
        MergeAction action, ParameterValues actionValues)
    {
        var node = SqlSemanticBuilder.AppendMergeClause(command.Merge, new(match, predicate?.Node, action));
        var captured = ParameterValues.MergeCaptured(command.Captured, predicate?.Captured ?? ParameterValues.Empty);
        return new(node, ParameterValues.MergeCaptured(captured, actionValues));
    }
}
