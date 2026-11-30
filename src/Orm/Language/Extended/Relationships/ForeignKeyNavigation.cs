using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A completed foreign key together with the typed row projections of its two physical tables.</summary>
public sealed class SqlRecordReference<TChild, TParent>
{
    private readonly NavigationSide<TChild> child;
    private readonly NavigationSide<TParent> parent;

    internal SqlRecordReference(SqlConstraint constraint, SqlTableRow<TChild> childRows, SqlTableRow<TParent> parentRows)
    {
        ArgumentNullException.ThrowIfNull(constraint);
        var key = constraint.Node;
        if (key.Kind != DdlConstraintKind.ForeignKey || key.SourceRelation is not { } childId ||
            key.ReferencedRelation is not { } parentId || key.Columns.IsEmpty ||
            key.SourceFields.Length != key.Columns.Length || key.TargetFields.Length != key.Columns.Length ||
            key.ReferencedColumns.Length != key.Columns.Length)
            throw NavigationSide.Invalid("Navigation requires a completed, relation-bound foreign key.");

        var foreignFields = key.SourceFields.Select(RequireField).ToImmutableArray();
        child = new(childRows, childId, foreignFields);
        var parentQuery = parentRows.Query();
        if (parentQuery.Node is not SelectNode { From: TableNode parentTable } || parentTable.Relation != parentId)
            throw NavigationSide.Scope();
        var referenced = key.TargetFields.Select(RequireField).ToDictionary(
            column => column.Name.Segments.Single(), StringComparer.Ordinal);
        var mapped = referenced.Keys.ToHashSet(StringComparer.Ordinal);
        // ReferenceImpl.table reads the referenced unique key's declaration order and truncates to the shorter degree.
        var declarations = parentTable.Keys.Where(k => !k.IsPartial && k.Columns.Length >= mapped.Count &&
            mapped.SetEquals(k.Columns.Take(mapped.Count))).ToArray();
        if (declarations.Length != 1)
            throw NavigationSide.Invalid("Expected one declared referenced key with the foreign key's leading columns.");
        parent = new(parentRows, parentId, [.. declarations[0].Columns.Take(mapped.Count).Select(name => referenced[name])]);
        for (int i = 0; i < child.Columns.Length; i++)
        {
            SqlSemanticBuilder.RequireMatch(child.Columns[i].Type, parent.Columns[i].Type, "Reference.Key", allowNullablePair: true);
            if (child.Columns[i].ConversionId != parent.Columns[i].ConversionId)
                throw SqlSemanticBuilder.TypeMismatch("Reference.Key.Conversion");
        }
    }

    private static ColumnNode RequireField(ColumnNode? column) =>
        column ?? throw NavigationSide.Invalid("The foreign key requires concrete source and referenced column witnesses.");

    /// <summary>Builds the parent table filtered by one child record's current foreign-key values.</summary>
    public DerivedTable<TParent> Parent(SqlTableRecord<TChild> record) => Parents([record]);

    /// <summary>Builds the parent table filtered by any supplied child record.</summary>
    public DerivedTable<TParent> Parents(params SqlTableRecord<TChild>[] records) => Parents((IEnumerable<SqlTableRecord<TChild>>)records);

    /// <summary>Freezes the child records in enumeration order and selects their parents.</summary>
    public DerivedTable<TParent> Parents(IEnumerable<SqlTableRecord<TChild>> records) => parent.Filter(child, records);

    /// <summary>Builds the child table filtered by one parent record's current key values.</summary>
    public DerivedTable<TChild> Children(SqlTableRecord<TParent> record) => Children([record]);

    /// <summary>Builds the child table filtered by any supplied parent record.</summary>
    public DerivedTable<TChild> Children(params SqlTableRecord<TParent>[] records) => Children((IEnumerable<SqlTableRecord<TParent>>)records);

    /// <summary>Freezes the parent records in enumeration order and selects their children.</summary>
    public DerivedTable<TChild> Children(IEnumerable<SqlTableRecord<TParent>> records) => child.Filter(parent, records);
}

/// <summary>Builds composable foreign-key table expressions from materialized SQL records.</summary>
public static class ForeignKeyNavigation
{
    /// <summary>Binds both declared output row shapes to a completed physical foreign key.</summary>
    public static SqlRecordReference<TChild, TParent> RecordReference<TChild, TParent>(this SqlConstraint key,
        SqlTableRow<TChild> child, SqlTableRow<TParent> parent) => new(key, child, parent);

    /// <summary>Returns this child's parent table expression.</summary>
    public static DerivedTable<TParent> Parent<TChild, TParent>(this SqlTableRecord<TChild> record,
        SqlRecordReference<TChild, TParent> key) => key.Parent(record);

    /// <summary>Returns the parent table expression for a sequence of child records.</summary>
    public static DerivedTable<TParent> Parents<TChild, TParent>(this IEnumerable<SqlTableRecord<TChild>> records,
        SqlRecordReference<TChild, TParent> key) => key.Parents(records);

    /// <summary>Returns this parent's child table expression.</summary>
    public static DerivedTable<TChild> Children<TChild, TParent>(this SqlTableRecord<TParent> record,
        SqlRecordReference<TChild, TParent> key) => key.Children(record);

    /// <summary>Returns the child table expression for a sequence of parent records.</summary>
    public static DerivedTable<TChild> Children<TChild, TParent>(this IEnumerable<SqlTableRecord<TParent>> records,
        SqlRecordReference<TChild, TParent> key) => key.Children(records);
}

internal static class NavigationSide
{
    internal static KordaOrmException Scope() =>
        new("KORM-SCOPE-001", "ForeignKey.Navigation", "The record or projection belongs to a different physical relation.");
    internal static KordaOrmException Invalid(string message) => new("KORM-QUERY-002", "ForeignKey.Navigation", message);
}

internal sealed class NavigationSide<T>
{
    private readonly Query<T> tableQuery;
    private readonly TableNode table;
    internal ImmutableArray<ColumnNode> Columns { get; }

    internal NavigationSide(SqlTableRow<T> rows, RelationId id, ImmutableArray<ColumnNode> keys)
    {
        tableQuery = rows.Query();
        if (tableQuery.Node is not SelectNode { From: TableNode physical } || physical.Relation != id)
            throw NavigationSide.Scope();
        table = physical;
        var fields = tableQuery.Projection.Fields;
        SqlSemanticBuilder.RequireFlat(tableQuery.Projection.Shape, fields.Length);
        var declared = new Dictionary<string, ColumnNode>(StringComparer.Ordinal);
        for (int i = 0; i < fields.Length; i++)
        {
            var node = QueryProjection.Payload(fields[i]).Node;
            if (SqlSemanticBuilder.Unalias(node) is not ColumnNode column || column.Relation != id ||
                column.Name.Segments.Length != 1 || tableQuery.Projection.Shape.Columns[i].Alias != column.Name.Segments[0] ||
                !declared.TryAdd(column.Name.Segments[0], column))
                throw NavigationSide.Invalid("The table projection requires distinct, physically named columns.");
        }
        Columns = [.. keys.Select(key => key.Relation == id && declared.TryGetValue(key.Name.Segments.Single(), out var column) &&
            column.Type == key.Type && column.ConversionId == key.ConversionId
            ? column : throw NavigationSide.Invalid("A foreign-key column is absent or has a different SQL descriptor or conversion."))];
    }

    internal DerivedTable<T> Filter<TSource>(NavigationSide<TSource> source, IEnumerable<SqlTableRecord<TSource>> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        // Each tuple equality is an AND of ordinary SQL comparisons. OR over tuples preserves IN's
        // three-valued logic, including nullable key components. An empty input excludes every row.
        var tuples = new List<Condition>();
        foreach (var record in records)
        {
            ArgumentNullException.ThrowIfNull(record);
            var cells = source.KeyValues(record);
            Condition? tuple = null;
            for (int i = 0; i < Columns.Length; i++)
            {
                var cell = cells[i];
                var term = new Condition(SqlSemanticBuilder.Compare(ComparisonKind.Eq, Columns[i], cell.Node), cell.Captured);
                tuple = tuple is null ? term : tuple.And(term);
            }
            tuples.Add(tuple!);
        }
        var predicate = tuples.Count == 0 ? Sql.False() : Any(tuples, 0, tuples.Count);
        return tableQuery.Where(predicate).AsTable(table.Alias ?? table.Name.Segments[^1]);
    }

    // Keep the tree shallow for large collections, preserving left-to-right parameter occurrences.
    private static Condition Any(List<Condition> tuples, int start, int count)
    {
        if (count == 1) return tuples[start];
        int half = count / 2;
        var left = Any(tuples, start, half);
        var right = Any(tuples, start + half, count - half);
        return new(SqlSemanticBuilder.Junction(BooleanKind.Or, left.Node, right.Node),
            ParameterValues.MergeCaptured(left.Captured, right.Captured));
    }

    private ImmutableArray<IFieldPayload> KeyValues(SqlTableRecord<T> record)
    {
        if (record.Table.Id != table.Relation) throw NavigationSide.Scope();
        var schema = record.Row.FieldsRow.Fields();
        var values = record.Row.ValuesRow.Fields();
        var ordinals = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int j = 0; j < schema.Length; j++)
        {
            if (SqlSemanticBuilder.Unalias(QueryProjection.Payload(schema[j]).Node) is not ColumnNode col ||
                col.Relation != table.Relation || !ordinals.TryAdd(col.Name.Segments.Single(), j))
                throw NavigationSide.Invalid("Record fields must identify distinct physical columns of their owning table.");
        }
        var result = ImmutableArray.CreateBuilder<IFieldPayload>(Columns.Length);
        foreach (var column in Columns)
        {
            if (!ordinals.TryGetValue(column.Name.Segments.Single(), out int index) ||
                SqlSemanticBuilder.Unalias(QueryProjection.Payload(schema[index]).Node) is not ColumnNode source ||
                source.Type != column.Type || source.ConversionId != column.ConversionId)
                throw NavigationSide.Invalid("The record does not supply the required key column with its declared mapping.");
            result.Add(QueryProjection.Payload(values[index]));
        }
        return result.MoveToImmutable();
    }

}
