using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>The explicitly touched physical columns and values of one record.</summary>
public sealed class InsertRecord
{
    internal ImmutableArray<Assignment> Cells { get; }
    /// <summary>Freezes the supplied touched columns in their declaration order.</summary>
    public InsertRecord(params Assignment[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Any(cell => cell is null)) throw new ArgumentException("Expected a touched assignment.", nameof(cells));
        Cells = cells.ToImmutableArray();
    }
}

/// <summary>Builds INSERT rows from ordered sets of explicitly touched target columns.</summary>
public sealed class InsertSetRows
{
    private readonly InsertBuilder initial;
    private readonly ImmutableArray<ImmutableArray<Assignment>> rows;
    private readonly bool nextRow;
    internal InsertSetRows(InsertBuilder initial) : this(initial, [], true)
    {
        var node = (InsertNode)initial.Node;
        if (!node.Columns.IsEmpty || node.Source is not null || node.Conflict is not null)
            throw DmlValidator.Invalid("InsertSet", "Start INSERT SET with a target and no prior source.");
    }

    private InsertSetRows(InsertBuilder initial, ImmutableArray<ImmutableArray<Assignment>> rows, bool nextRow) =>
        (this.initial, this.rows, this.nextRow) = (initial, rows, nextRow);

    /// <summary>Closes the current row. A trailing or repeated call adds no empty row.</summary>
    public InsertSetRows NewRecord() => nextRow ? this : new(initial, rows, true);

    /// <summary>Writes the touched fields into the current row, replacing earlier values for the same column.</summary>
    public InsertSetRows Set(InsertRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Cells.IsEmpty) return this;
        var target = ((InsertNode)initial.Node).Target;
        var current = nextRow ? ImmutableArray<Assignment>.Empty : rows[^1];
        foreach (var cell in record.Cells)
            current = InsertAssignments.Put(target, current, cell);
        return new(initial, nextRow ? rows.Add(current) : rows.SetItem(rows.Length - 1, current), false);
    }

    /// <summary>Appends complete touched records without requiring separators between batches.</summary>
    public InsertSetRows Set(IEnumerable<InsertRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var current = this;
        foreach (var record in records) current = current.Set(record).NewRecord();
        return current;
    }

    /// <summary>Appends a batch of complete touched records in order.</summary>
    public InsertSetRows Set(params InsertRecord[] records) => Set((IEnumerable<InsertRecord>)records);

    /// <summary>Starts a fresh row before writing the touched cells of this record.</summary>
    public InsertSetRows AddRecord(InsertRecord record) => NewRecord().Set(record);

    /// <summary>Normalizes the ordered column union and materializes each row's missing nullable cells as SQL NULL.</summary>
    public InsertBuilder AsInsert()
    {
        if (rows.IsEmpty) throw DmlValidator.Invalid("InsertSet", "The INSERT has no touched columns.");
        var insert = (InsertNode)initial.Node;
        var columns = new List<ColumnNode>();
        var positions = new Dictionary<string,int>(StringComparer.Ordinal);
        foreach (var row in rows)
            foreach (var cell in row)
            {
                var c = cell.Node.Target;
                string name = c.Name.Segments[0];
                if (positions.TryAdd(name, columns.Count)) columns.Add(c);
                else InsertAssignments.RequireSameColumn(columns[positions[name]], c);
            }
        var captured = initial.Captured;
        var result = ImmutableArray.CreateBuilder<ImmutableArray<SqlNode>>(rows.Length);
        foreach (var row in rows)
        {
            var values = new SqlNode[columns.Count];
            foreach (var cell in row)
            {
                values[positions[cell.Node.Target.Name.Segments[0]]] = cell.Node.Value;
                captured = ParameterValues.MergeCaptured(captured, cell.Captured);
            }
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] is not null) continue;
                var column = columns[i];
                if (column.Type.Nullability != SqlNullability.Nullable)
                    throw DmlValidator.Invalid("InsertSet", "A sparse row has no value for a nonnullable target column.");
                values[i] = SqlSemanticBuilder.Literal(new TypedLiteral.NullValue(), column.Type);
            }
            result.Add(values.ToImmutableArray());
        }
        return new(insert with { Columns = columns.ToImmutableArray(), Source = new ValuesSource(result.MoveToImmutable()) }, captured);
    }

    /// <summary>Chooses the ordered conflict columns after completing all touched input rows.</summary>
    public ConflictBuilder OnConflict(params IField[] columns) => AsInsert().OnConflict(columns);

    /// <summary>Uses an explicit any-unique-key conflict intent.</summary>
    public ConflictBuilder OnAnyUniqueKey() => AsInsert().OnAnyUniqueKey();

    /// <summary>Returns the explicitly declared projection of the completed INSERT.</summary>
    public ReturningMutation<T> Returning<T>(Projection<T> projection) => AsInsert().Returning(projection);
}

internal static class InsertAssignments
{
    internal static ImmutableArray<Assignment> Put(TableNode table, ImmutableArray<Assignment> cells, Assignment cell,
        bool preservePrevious = false)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var target = cell.Node.Target;
        if (target.Relation != table.Relation)
            throw DmlValidator.Invalid("InsertSet", "Each assignment must target this physical relation.");
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i].Node.Target.Name.Segments[0] != target.Name.Segments[0]) continue;
            RequireSameColumn(cells[i].Node.Target, target);
            if (preservePrevious)
                cell = new(cell.Node with { Previous = cells[i].Node }, ParameterValues.MergeCaptured(cells[i].Captured, cell.Captured));
            return cells.SetItem(i, cell);
        }
        return cells.Add(cell);
    }

    internal static void RequireSameColumn(ColumnNode previous, ColumnNode next)
    {
        if (previous.Type != next.Type || previous.ConversionId != next.ConversionId)
            throw DmlValidator.Invalid("InsertSet", "One physical column cannot have conflicting descriptors.");
    }
}
