using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A declared composite constructor retaining its QOM arguments and resulting SQL field.</summary>
public sealed class SqlCompositeConstructor<T>
{
    /// <summary>The SQL type owning the record.</summary>
    public SqlComposite<T> Declaration { get; }
    /// <summary>The original SQL arguments in attribute order.</summary>
    public ImmutableArray<IField> Arguments { get; }
    /// <summary>The validated constructor expression.</summary>
    public Field<T> Field { get; }
    internal SqlCompositeConstructor(SqlComposite<T> declaration, IField[] arguments)
    {
        Declaration = declaration;
        Arguments = [.. arguments];
        Field = declaration.Construct(Arguments.ToArray());
    }
}

/// <summary>A static record carrying typed captured values from a declared table.</summary>
public sealed class SqlTableRecord<T>
{
    /// <summary>The table or relation qualifying this row.</summary>
    public TableLike Table { get; }
    /// <summary>The schema and captured value rows in matching ordinal order.</summary>
    public SqlRowRecord<RowExpressionN> Row { get; }
    internal SqlTableRecord(TableLike table, SqlRowRecord<RowExpressionN> row) => (Table, Row) = (table, row);

    /// <summary>Returns the declared primary key fields and current captured key values in key order.</summary>
    public SqlRowRecord<RowExpressionN> Key()
    {
        if (Table.Node is not TableNode physical || physical.Keys.Where(k => k.IsPrimary && !k.IsPartial).ToArray() is not [var primary])
            throw new KordaOrmException("KORM-QUERY-002", "TableRecord.Key", "A table record needs its declared primary key.");
        var fields = Row.FieldsRow.Fields();
        var values = Row.ValuesRow.Fields();
        var columns = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < fields.Length; i++)
        {
            if (SqlSemanticBuilder.Unalias(QueryProjection.Payload(fields[i]).Node) is not ColumnNode column ||
                !columns.TryAdd(column.Name.Segments[^1], i))
                throw new KordaOrmException("KORM-QUERY-002", "TableRecord.Key", "The table projection has an ambiguous key column.");
        }
        var schema = new IField[primary.Columns.Length];
        var captured = new IField[schema.Length];
        for (int i = 0; i < schema.Length; i++)
        {
            if (!columns.TryGetValue(primary.Columns[i], out var at))
                throw new KordaOrmException("KORM-QUERY-002", "TableRecord.Key", "A declared key column is missing from the record projection.");
            schema[i] = fields[at];
            captured[i] = values[at];
        }
        return new(Sql.Row(schema), Sql.Row(captured));
    }
}
