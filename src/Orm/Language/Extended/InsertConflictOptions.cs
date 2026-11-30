namespace Korda.Orm;

/// <summary>Immutable conflict flags, assignments and predicates for the low-level INSERT query surface.</summary>
public sealed partial class InsertConflictOptions
{
    private readonly ConflictBuilder arbiter;
    private readonly ConflictAction? action;
    private readonly InsertConflictUpdate assignments;
    private readonly Condition? predicate;

    internal InsertConflictOptions(ConflictBuilder arbiter) : this(arbiter, null, arbiter.BeginUpdate(), null) { }
    private InsertConflictOptions(ConflictBuilder arbiter, ConflictAction? action, InsertConflictUpdate assignments, Condition? predicate) =>
        (this.arbiter, this.action, this.assignments, this.predicate) = (arbiter, action, assignments, predicate);

    /// <summary>Enables or disables the update action, preserving the pending assignment map.</summary>
    public InsertConflictOptions OnDuplicateKeyUpdate(bool flag) =>
        new(arbiter, flag ? ConflictAction.DoUpdate : action == ConflictAction.DoUpdate ? null : action, assignments, predicate);

    /// <summary>Enables ignore and clears previous updates. Disabling ignore preserves other pending state.</summary>
    public InsertConflictOptions OnDuplicateKeyIgnore(bool flag) => flag
        ? new(arbiter, ConflictAction.DoNothing, arbiter.BeginUpdate(), null)
        : new(arbiter, action == ConflictAction.DoNothing ? null : action, assignments, predicate);

    /// <summary>Updates the pending value for one field using its declared capture policy.</summary>
    public InsertConflictOptions AddValueForUpdate<T>(Field<T> field, T value) =>
        new(arbiter, action, assignments.Set(field, value), predicate);

    /// <summary>Updates the pending SQL expression for one field.</summary>
    public InsertConflictOptions AddValueForUpdate<T>(Field<T> field, Field<T> value) =>
        new(arbiter, action, assignments.Set(field, value), predicate);

    /// <summary>Updates the touched columns from a typed field map.</summary>
    public InsertConflictOptions AddValuesForUpdate(IReadOnlyDictionary<IField,object?> fields) =>
        new(arbiter, action, assignments.Set(fields), predicate);

    /// <summary>Updates the touched cells of the supplied record.</summary>
    public InsertConflictOptions SetRecordForUpdate(InsertRecord record) =>
        new(arbiter, action, assignments.Set(record), predicate);

    /// <summary>Combines the ordered conditions with the stored conflict update predicate.</summary>
    public InsertConflictOptions AddConditions(ConditionOperator kind, IEnumerable<Condition> conditions)
    {
        var result = MutationPredicates.Combine(predicate?.Node, predicate?.Captured ?? ParameterValues.Empty, kind, conditions);
        return result is null ? this : new(arbiter, action, assignments, result);
    }

    /// <summary>Combines the supplied conditions with the stored conflict update predicate.</summary>
    public InsertConflictOptions AddConditions(ConditionOperator kind, params Condition[] conditions) =>
        AddConditions(kind, (IEnumerable<Condition>)conditions);

    /// <summary>Conjoins conditions with the retained update predicate.</summary>
    public InsertConflictOptions AddConditions(IEnumerable<Condition> conditions) => AddConditions(ConditionOperator.And, conditions);

    /// <summary>Conjoins the supplied predicates in order.</summary>
    public InsertConflictOptions AddConditions(params Condition[] conditions) => AddConditions(ConditionOperator.And, conditions);

    /// <summary>Builds the selected conflict action or an ordinary INSERT if both flags are disabled.</summary>
    public InsertBuilder AsInsert()
    {
        if (action == ConflictAction.DoNothing) return arbiter.DoNothing();
        if (action != ConflictAction.DoUpdate) return new(arbiter.Node, MutationModel.Captures(arbiter.Node, arbiter.Captured));
        var command = assignments.AsInsert();
        return predicate is null ? command : command.ConflictUpdateWhere(predicate);
    }
}

/// <summary>A named unique constraint owned by a declared target table.</summary>
public sealed class InsertUniqueConstraint
{
    internal Table Table { get; }
    internal SqlName Name { get; }
    /// <summary>Defines the database constraint name and its declaring relation.</summary>
    public InsertUniqueConstraint(Table table, SqlName name)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(name);
        if (name.Segments.Length != 1)
            throw DmlValidator.Invalid("InsertConstraint", "A constraint name must be a single unqualified identifier.");
        (Table, Name) = (table, name);
    }
}

public static partial class DmlOperations
{
    /// <summary>Declares the conflict target from a relation-owned named constraint.</summary>
    public static ConflictBuilder OnConflictUniqueConstraint(this InsertBuilder command, InsertUniqueConstraint key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (((InsertNode)command.Node).Target.Relation != key.Table.Id)
            throw DmlValidator.Invalid("InsertConstraint", "The named unique constraint belongs to another relation.");
        return command.OnConflictConstraint(key.Name);
    }

    /// <summary>Starts low-level conflict options with an any-unique-key intent.</summary>
    public static InsertConflictOptions ConflictOptions(this InsertBuilder command) => InsertConflictOptions.Inspect(command);

    /// <summary>Starts low-level conflict options using the explicit conflict target.</summary>
    public static InsertConflictOptions ConflictOptions(this ConflictBuilder arbiter) => new(arbiter);
}
