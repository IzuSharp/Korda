using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>An immutable INSERT with a declared input vector and composable rows.</summary>
public abstract class InsertRowSet<TSelf> : Mutation where TSelf : InsertRowSet<TSelf>
{
    internal ImmutableArray<IField> Fields { get; }
    internal InsertBuilder Command { get; }
    internal InsertRowSet(InsertBuilder command, ImmutableArray<IField> fields) : base(command.Node, command.Captured) =>
        (Command, Fields) = (command, fields);

    internal abstract TSelf Copy(InsertBuilder statement);

    /// <summary>Uses this input as the foundation INSERT handle.</summary>
    public InsertBuilder AsInsert() => Command;

    /// <summary>Appends one row from a checked collection, freezing values against each declared type.</summary>
    public TSelf Values<T>(ICollection<T> values) => Copy(Command.Values(MergeInputRows.Capture(Fields, values)));

    /// <summary>Uses the specified ordered physical columns as a conflict arbiter.</summary>
    public ConflictBuilder OnConflict(params IField[] columns) => Command.OnConflict(columns);

    /// <summary>Uses a named unique constraint as a conflict arbiter.</summary>
    public ConflictBuilder OnConflictConstraint(SqlName name) => Command.OnConflictConstraint(name);

    /// <summary>Allows any applicable unique key to select the conflict.</summary>
    public ConflictBuilder OnAnyUniqueKey() => Command.OnAnyUniqueKey();

    /// <summary>Appends ordered CTE declarations without changing the input carriers.</summary>
    public TSelf With(params Cte[] definitions) => Copy(Command.With(definitions));

    internal TSelf ExpressionRow(RowValueNode row, ParameterValues captured)
    {
        var node = SqlSemanticBuilder.AppendInsertRow((InsertNode)Node, row.Items, row.Types);
        return Copy(new(node, ParameterValues.MergeCaptured(Captured, captured)));
    }

    internal TSelf Batch<T>(IEnumerable<T> input, Func<TSelf, T, TSelf> append)
    {
        ArgumentNullException.ThrowIfNull(input);
        var result = (TSelf)this;
        foreach (var row in input) result = append(result, row);
        return result;
    }
}

/// <summary>An INSERT whose input degree and component descriptors are checked at construction.</summary>
public sealed class InsertRowsN : InsertRowSet<InsertRowsN>
{
    internal InsertRowsN(InsertBuilder command, ImmutableArray<IField> fields) : base(command, fields) { }
    internal override InsertRowsN Copy(InsertBuilder statement) => new(statement, Fields);

    /// <summary>Appends one ordered row of typed values or SQL expressions.</summary>
    public InsertRowsN Values(params object?[] items) => Copy(Command.Values(MergeInputRows.Capture(Fields, items)));

    /// <summary>Appends SQL fields in the declared input order.</summary>
    public InsertRowsN Values(params IField[] fields) => Copy(Command.Values(fields));

    /// <summary>Appends the fields of a prepared SQL row expression.</summary>
    public InsertRowsN Values(RowExpressionN row) => ExpressionRow(row.Node, row.Captured);

    /// <summary>Appends a record using its ordered physical cells and closed, checked carriers.</summary>
    public InsertRowsN Values(DynamicRecord record) => Copy(Command.Values(MergeInputRows.Capture(Fields, record)));

    /// <summary>Appends declared scalar records in enumeration order.</summary>
    public InsertRowsN ValuesOfRecords(params DynamicRecord[] records) => ValuesOfRecords((IEnumerable<DynamicRecord>)records);

    /// <summary>Appends declared scalar records in enumeration order.</summary>
    public InsertRowsN ValuesOfRecords(IEnumerable<DynamicRecord> records) =>
        Batch(records, static (command, record) => command.Values(record));

    /// <summary>Appends SQL rows in enumeration order.</summary>
    public InsertRowsN ValuesOfRows(params RowExpressionN[] rows) => ValuesOfRows((IEnumerable<RowExpressionN>)rows);

    /// <summary>Appends SQL rows in enumeration order.</summary>
    public InsertRowsN ValuesOfRows(IEnumerable<RowExpressionN> rows) => Batch(rows, static (command, row) => command.Values(row));

    /// <summary>Uses the query's checked result shape as the complete INSERT source.</summary>
    public InsertBuilder Select<T>(Query<T> source) => Command.FromSelect(source);
}

public static partial class DmlOperations
{
    /// <summary>Establishes a runtime-degree input schema before adding INSERT rows.</summary>
    public static InsertRowsN Columns(this InsertBuilder command, params IField[] fields) =>
        command.Columns((IEnumerable<IField>)fields);

    /// <summary>Freezes a runtime-degree input schema in enumeration order.</summary>
    public static InsertRowsN Columns(this InsertBuilder command, IEnumerable<IField> fields)
    {
        var frozen = fields.ToImmutableArray();
        return new(DeclareInsertColumns(command, frozen), frozen);
    }

    internal static InsertBuilder DeclareInsertColumns(InsertBuilder statement, ImmutableArray<IField> fields)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var original = (InsertNode)statement.Node;
        if (fields.IsEmpty || original.Source is not null || !original.Columns.IsEmpty || original.Conflict is not null)
            throw DmlValidator.Invalid("InsertColumns", "Declare nonempty columns before appending any source or conflict action.");
        var columns = DmlValidator.Columns(original.Target, fields.ToArray(), "InsertColumns");
        return new(original with { Columns = columns }, statement.Captured);
    }
}

public static partial class Sql
{
    /// <summary>Declares the input columns of a runtime-degree INSERT in enumeration order.</summary>
    public static InsertRowsN InsertInto(Table target, IEnumerable<IField> fields) => InsertInto(target).Columns(fields);
}
