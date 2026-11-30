// Adapted from jOOQ 3.21.10 DSL.table(Result), DSL.table(Record...) and Values.assertNotEmpty.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A finite SQL relation built from frozen records and their original field names.</summary>
public sealed class RecordTable : TableLike
{
    /// <summary>The fixed SQL names, descriptors and conversions of the record fields.</summary>
    public ResultShape Shape { get; }
    internal RecordTable(TableLike source, ResultShape shape) : base(source.Id, source.Node, source.Captured) => Shape = shape;
    /// <summary>Gets one named, typed column of the relation.</summary>
    public Field<T> Column<T>(string name, SqlType<T> type) =>
        Node is DerivedTableNode source ? ProjectedColumn.Create(this, source.Alias, Shape, name, type) :
        throw new KordaOrmException("KORM-QUERY-002", "Table.Record.Column", "The empty source exposes no columns.");
}

public static partial class Sql
{
    /// <summary>Builds a one-row relation from the SQL record's captured values.</summary>
    public static RecordTable TableFrom<T>(SqlTableRecord<T> record) => Records([record]);

    /// <summary>Builds a relation from ordered records. The zero-argument relation is the optional one-row source.</summary>
    public static RecordTable TableFrom<T>(params SqlTableRecord<T>[] records) =>
        records is null || records.Length == 0 ? new RecordTable(NoTable(), ResultShape.Flat([])) : Records(records);

    /// <summary>Builds a VALUES relation from a nonempty materialized result.</summary>
    public static RecordTable TableFrom<T>(IEnumerable<SqlTableRecord<T>> records) => Records(records.ToArray());

    private static RecordTable Records<T>(SqlTableRecord<T>[] records)
    {
        if (records.Length == 0) throw new KordaOrmException("KORM-QUERY-002", "Table.Result", "A VALUES result requires at least one record.");
        var fields = records[0].Row.FieldsRow.Fields();
        var columns = fields.Select((field, i) =>
        {
            var payload = QueryProjection.Payload(field);
            return SqlSemanticBuilder.ProjectColumn(payload.Node, field.TypeDescriptor, i, ordinalAliases: false);
        }).ToImmutableArray();
        foreach (var record in records)
        {
            var shape = record.Row.FieldsRow.Node;
            if (shape.Items.Length != columns.Length || columns.Any(c =>
                shape.Types[c.Ordinal] != c.Type || shape.ConversionIds[c.Ordinal] != c.ConversionId))
                throw SqlSemanticBuilder.TypeMismatch("Table.Result");
        }
        var table = ValuesRelation<DynamicRecord>(records.Select(r => (IRowPayload)r.Row.ValuesRow).ToArray(), columns);
        return new(table, table.Shape);
    }
}
