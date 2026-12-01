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
        var fields = Row.FieldsRow.Fields();
        var values = Row.ValuesRow.Fields();
        var positions = PrimaryKeyOrdinals(Table.Node, fields);
        return new(Sql.Row(positions.Select(index => fields[index]).ToArray()), Sql.Row(positions.Select(index => values[index]).ToArray()));
    }

    internal static int[] PrimaryKeyOrdinals(SqlNode? table, IReadOnlyList<IField> fields)
    {
        if (table is not TableNode physical || physical.Keys.Where(k => k.IsPrimary && !k.IsPartial).ToArray() is not [var primary])
            throw new KordaOrmException("KORM-QUERY-002", "TableRecord.Key", "A table record needs its declared primary key.");
        var columns = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < fields.Count; i++)
        {
            if (SqlSemanticBuilder.Unalias(QueryProjection.Payload(fields[i]).Node) is not ColumnNode column ||
                !columns.TryAdd(column.Name.Segments[^1], i))
                throw new KordaOrmException("KORM-QUERY-002", "TableRecord.Key", "The table projection has an ambiguous key column.");
        }
        var positions = new int[primary.Columns.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            if (!columns.TryGetValue(primary.Columns[i], out var at))
                throw new KordaOrmException("KORM-QUERY-002", "TableRecord.Key", "A declared key column is missing from the record projection.");
            positions[i] = at;
        }
        return positions;
    }
}
