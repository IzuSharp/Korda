using System.Collections.Immutable;

namespace Korda.Orm;

internal static partial class SqlSemanticBuilder
{
    // The downstream Nested assembly supplies its closed NestedRow<T> carrier.
    internal static Field<TOptional> OptionalRow<T,TOptional>(Projection<T> projection, SqlType<TOptional> resultType,
        Table? nullableRelation, IField? key, string mappingId, NestedBudget? budget = null)
    {
        if (resultType.Descriptor.Id.Value != "nested.optional" || resultType.Descriptor.Nullability != SqlNullability.NonNull)
            throw TypeMismatch("Nested.Optional.Result");
        var items = QueryProjection.Items(projection);
        var shape = CollectionShape(projection, mappingId, budget);
        NestedPresencePolicy policy;
        SqlNode? discriminator = null;
        var captures = projection.Captured;
        if (key != null)
        {
            discriminator = Unalias(QueryProjection.Payload(key).Node);
            if (nullableRelation == null || discriminator is not ColumnNode c || c.Relation != nullableRelation.Id ||
                c.Type.Nullability != SqlNullability.NonNull || !nullableRelation.Node.Keys.Any(k => !k.IsPartial && k.AllNotNull &&
                    k.Columns.Contains(c.Name.Segments[^1],StringComparer.Ordinal)))
                throw Presence("The presence key must be a non-null declared key column of the nullable relation.");
            var columns = items.SelectMany(i => LocalColumns(i.Expression)).ToArray();
            if (columns.Length == 0 || columns.Any(v => v.Relation != nullableRelation.Id))
                throw Presence("The optional payload and presence key must originate from the same relation.");
            policy = NestedPresencePolicy.Key;
            captures = ParameterValues.MergeCaptured(captures,QueryProjection.Payload(key).Captured);
        }
        else
        {
            if (nullableRelation != null) throw Presence("The nullable relation requires its explicit key.");
            foreach (var item in FlattenRequiredCells(items))
                if (!Effects(item).CanDuplicate) throw Presence("The all-null policy requires repeatable payload expressions.");
            policy = NestedPresencePolicy.AllNull;
        }

        var columnsWithPresence = ImmutableArray.CreateBuilder<ResultColumn>(shape.RowColumns.Length + 1);
        columnsWithPresence.Add(new(0,"__korda_n0_p",SqlTypes.Int64.Descriptor));
        foreach (var col in shape.RowColumns)
            columnsWithPresence.Add(col with {Ordinal=col.Ordinal+1, Alias=$"__korda_n0_c{col.Ordinal}",
                Type=col.Type with { Nullability=SqlNullability.Nullable }});
        var optional = new NestedShapeDescriptor(shape.Id + (policy == NestedPresencePolicy.Key ? ".key" : ".all-null"),
            columnsWithPresence.MoveToImmutable(), [.. shape.RowMembers.Select(m => m with {FirstOrdinal=m.FirstOrdinal+1})],
            shape.JsonMembers, policy, shape.Budget, shape.MappingId);
        return new(resultType,new NestedOptionalRowNode(items,discriminator,optional),captures);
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
