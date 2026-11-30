using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    // The downstream Nested assembly supplies its closed NestedRow<T> carrier.
    internal static Field<TOptional> OptionalRow<T,TOptional>(Projection<T> projection, SqlType<TOptional> resultType,
        Table? nullableRelation, IField? key, string mappingId, NestedBudget? budget = null)
    {
        var node = OptionalRow(QueryProjection.Items(projection), resultType.Descriptor,
            nullableRelation?.Node, key is null ? null : QueryProjection.Payload(key).Node, mappingId, budget);
        var captured = key is null ? projection.Captured :
            ParameterValues.MergeCaptured(projection.Captured, QueryProjection.Payload(key).Captured);
        return new(resultType, node, captured);
    }

    internal static NestedOptionalRowNode OptionalRow(ImmutableArray<ProjectionItem> items, SqlTypeDescriptor resultType,
        TableNode? nullableRelation, SqlNode? key, string mappingId, NestedBudget? budget = null)
    {
        if (resultType.Nullability != SqlNullability.NonNull) throw TypeMismatch("Nested.Optional.Result");
        var shape = CollectionShape(items, mappingId, budget);
        NestedPresencePolicy policy;
        SqlNode? discriminator = null;
        if (key != null)
        {
            discriminator = Unalias(key);
            if (nullableRelation == null || discriminator is not ColumnNode c || c.Relation != nullableRelation.Relation ||
                c.Type.Nullability != SqlNullability.NonNull || !nullableRelation.Keys.Any(k => !k.IsPartial && k.AllNotNull &&
                    k.Columns.Contains(c.Name.Segments[^1],StringComparer.Ordinal)))
                throw Presence("The presence key must be a non-null declared key column of the nullable relation.");
            var columns = items.SelectMany(i => LocalColumns(i.Expression)).ToArray();
            if (columns.Length == 0 || columns.Any(v => v.Relation != nullableRelation.Relation))
                throw Presence("The optional payload and presence key must originate from the same relation.");
            policy = NestedPresencePolicy.Key;
        }
        else
        {
            if (nullableRelation != null) throw Presence("The nullable relation requires its explicit key.");
            foreach (var item in FlattenRequiredCells(items))
                if (!Effects(item).CanDuplicate) throw Presence("The all-null policy requires repeatable payload expressions.");
            policy = NestedPresencePolicy.AllNull;
        }

        var columnsWithPresence = ImmutableArray.CreateBuilder<ResultColumn>(shape.RowColumns.Length + 1);
        var presenceType = SqlTypes.Int64.Descriptor;
        if (resultType.RuntimeClrType is null)
            presenceType = SqlTypeDescriptor.FromMetadata(presenceType.Id, presenceType.ClrIdentity, presenceType.Nullability, presenceType.Facets);
        columnsWithPresence.Add(new(0, "__korda_n0_p", presenceType));
        foreach (var col in shape.RowColumns)
            columnsWithPresence.Add(col with {Ordinal=col.Ordinal+1, Alias=$"__korda_n0_c{col.Ordinal}",
                Type=col.Type with { Nullability=SqlNullability.Nullable }});
        var optional = new NestedShapeDescriptor(shape.Id + (policy == NestedPresencePolicy.Key ? ".key" : ".all-null"),
            columnsWithPresence.MoveToImmutable(), [.. shape.RowMembers.Select(m => m with {FirstOrdinal=m.FirstOrdinal+1})],
            shape.JsonMembers, policy, shape.Budget, shape.MappingId);
        return new(items, discriminator, optional);
    }

    internal static IEnumerable<SqlNode> FlattenRequiredCells(ImmutableArray<ProjectionItem> items)
    {
        foreach (var item in items)
        {
            if (item.Expression is NestedRowNode row)
                foreach (var leaf in FlattenRequiredCells(row.Items)) yield return leaf;
            else if (item.Expression is NestedOptionalRowNode or NestedMultisetNode)
                throw Presence("This all-null policy requires the physical discriminator or transport of the nested child.");
            else yield return item.Expression;
        }
    }

    private static IEnumerable<ColumnNode> LocalColumns(SqlNode node)
    {
        if (node is QueryNode) yield break;
        if (node is ColumnNode c) yield return c;
        foreach (var child in QueryExpressions.Children(node))
            foreach (var col in LocalColumns(child)) yield return col;
    }

    private static KordaOrmException Presence(string detail) => new("KORM-NESTED-001","Nested.Optional",detail);
}
