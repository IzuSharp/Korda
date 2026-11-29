using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A table with the closed projection defining its record shape and SQL column order.</summary>
public sealed class SqlTableRow<T>
{
    private readonly TableLike table;
    internal TableLike Relation => table;
    private readonly Projection<T> fields;
    private readonly RowExpressionN row;
    internal SqlTableRow(TableLike table, Projection<T> fields)
    {
        if (fields.Fields.Any(f => SqlSemanticBuilder.Unalias(QueryProjection.Payload(f).Node) is not ColumnNode c || c.Relation != table.Id))
            throw new KordaOrmException("KORM-SCOPE-001", "TableRow", "The table row requires columns bound to its own relation.");
        this.table = table;
        this.fields = fields;
        row = Sql.Row(fields.Fields);
    }

    /// <summary>Binds one result row using the ordinal SQL descriptors of this table declaration.</summary>
    public SqlTableRecord<T> Record(DynamicRecord values) => new(table, row.Record(values));

    /// <summary>Compares table columns positionally under SQL NULL semantics.</summary>
    public Condition Eq(SqlTableRow<T> other) => row.Eq(other.row);
    /// <summary>Tests table inequality under SQL NULL semantics.</summary>
    public Condition Ne(SqlTableRow<T> other) => row.Ne(other.row);
    /// <summary>Builds the complete query over this table declaration.</summary>
    public Query<T> Query() => Sql.Select(fields).From(table);
    /// <summary>Uses the table projection as a nested row field while retaining the originating relation.</summary>
    public SqlNestedTableField<T> AsField(string? mappingId = null, NestedBudget? budget = null) =>
        new(table, Sql.RowAsField(fields, mappingId, budget));
    /// <summary>Collects all rows of this table projection as a typed bag.</summary>
    public Field<ImmutableArray<T>> AsMultiset() => Sql.Multiset(Query());
    /// <summary>Assigns a name to the table bag.</summary>
    public Field<ImmutableArray<T>> AsMultiset(string alias) => Query().AsMultiset(alias);
    /// <summary>Uses an unqualified SQL identifier as the table bag's field alias.</summary>
    public Field<ImmutableArray<T>> AsMultiset(SqlName alias) => Query().AsMultiset(alias);
    /// <summary>Uses a field's static name as the table bag's alias.</summary>
    public Field<ImmutableArray<T>> AsMultiset(IField alias) => Query().AsMultiset(alias);
}

public static partial class Sql
{
    /// <summary>Declares the typed columns and their order for table-as-row operations.</summary>
    public static SqlTableRow<T> TableRow<T>(TableLike table, Projection<T> projection) => new(table, projection);
    /// <summary>Collects a typed table projection as a bag.</summary>
    public static Field<ImmutableArray<T>> Multiset<T>(SqlTableRow<T> table) => table.AsMultiset();
}
