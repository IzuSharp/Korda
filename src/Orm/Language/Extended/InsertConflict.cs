using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An INSERT conflict update with an ordered map of touched assignments.</summary>
public sealed class InsertConflictUpdate
{
    private readonly ConflictBuilder conflict;
    private readonly ImmutableArray<Assignment> cells;
    internal InsertConflictUpdate(ConflictBuilder conflict) : this(conflict, []) { }
    private InsertConflictUpdate(ConflictBuilder conflict, ImmutableArray<Assignment> cells) =>
        (this.conflict, this.cells) = (conflict, cells);

    internal ImmutableArray<Assignment> Cells => cells;
    internal InsertConflictUpdate WithArbiter(ConflictBuilder target) => new(target, cells);

    /// <summary>Writes the record's touched fields into the update action.</summary>
    public InsertConflictUpdate Set(InsertRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var result = cells;
        foreach (var cell in record.Cells)
            result = InsertAssignments.Put(conflict.Node.Target, result, cell);
        return new(conflict, result);
    }

    /// <summary>Assigns each inserted column from the proposed incoming record.</summary>
    public InsertConflictUpdate SetAllToExcluded() => SetExcluded([]);

    /// <summary>Assigns all inserted columns outside the declared unique keys.</summary>
    public InsertConflictUpdate SetNonKeyToExcluded() =>
        SetExcluded(conflict.Node.Target.Keys.SelectMany(key => key.Columns));

    /// <summary>Assigns all inserted columns outside the declared primary key.</summary>
    public InsertConflictUpdate SetNonPrimaryKeyToExcluded() =>
        SetExcluded(conflict.Node.Target.Keys.Where(key => key.IsPrimary).SelectMany(key => key.Columns));

    /// <summary>Assigns inserted columns outside the explicitly listed conflict columns.</summary>
    public InsertConflictUpdate SetNonConflictingKeyToExcluded() =>
        SetExcluded(conflict.Target.Columns.Select(column => column.Name.Segments[0]));

    private InsertConflictUpdate SetExcluded(IEnumerable<string> omitted)
    {
        var skip = omitted.Distinct(StringComparer.Ordinal).ToImmutableArray();
        var result = cells;
        foreach (var c in conflict.Node.Columns)
            if (!skip.Contains(c.Name.Segments[0], StringComparer.Ordinal))
                result = InsertAssignments.Put(conflict.Node.Target, result,
                    new(new(c, new ExcludedNode(c.Relation, c.Name, c.Type) { ColumnConversionId = c.ConversionId })
                    { OmittedKeys = skip }, ParameterValues.Empty), preservePrevious: !skip.IsEmpty);
        return new(conflict, result);
    }

    /// <summary>Completes the update using its final assignments.</summary>
    public InsertBuilder AsInsert() => conflict.DoUpdate(cells.ToArray());

    /// <summary>Filters the completed update action.</summary>
    public InsertBuilder Where(Condition condition) => AsInsert().Where(condition);

    /// <summary>Returns the explicitly declared projection of the completed update.</summary>
    public ReturningMutation<T> Returning<T>(Projection<T> projection) => AsInsert().Returning(projection);
}

public static partial class DmlOperations
{
    /// <summary>Begins adding touched fields to the UPDATE branch of a targeted conflict.</summary>
    public static InsertConflictUpdate BeginUpdate(this ConflictBuilder conflict) => new(conflict);

    /// <summary>Starts a conflict update admitting any declared unique key.</summary>
    public static InsertConflictUpdate OnDuplicateKeyUpdate(this InsertBuilder command) => command.OnAnyUniqueKey().BeginUpdate();

    /// <summary>Ignores a duplicate row on profiles that implement any-key DO NOTHING exactly.</summary>
    public static InsertBuilder OnDuplicateKeyIgnore(this InsertBuilder command) => command.OnAnyUniqueKey().DoNothing();

    /// <summary>Leaves the row unchanged for any admitted unique-key conflict.</summary>
    public static InsertBuilder OnConflictDoNothing(this InsertBuilder command) => command.OnAnyUniqueKey().DoNothing();

    /// <summary>Declares conflict columns in collection order.</summary>
    public static ConflictBuilder OnConflict(this InsertBuilder command, IEnumerable<IField> columns) => command.OnConflict(columns.ToArray());

    /// <summary>Applies ordered conflict fields and a SELECT source to a fresh statement.</summary>
    public static InsertBuilder SetSelect<T>(this InsertBuilder command, IField[] columns, Query<T> query) =>
        command.Columns(columns).Select(query);

    /// <summary>Applies a declared ordered target field collection and a SELECT source.</summary>
    public static InsertBuilder SetSelect<T>(this InsertBuilder command, IEnumerable<IField> columns, Query<T> query) =>
        command.Columns(columns).Select(query);
}
