using System.Collections.Immutable;
using Korda.Orm;

internal static class NestedPortableRecipeCases
{
    internal static void Run()
    {
        var child = Table.Define(Sql.Name("child"), [new(["id"], true, true)]);
        var key = child.Column("id", SqlTypes.Int32);
        var converted = child.Column("amount", SqlTypes.Int32, "cast.int32.checked");
        var projection = Sql.Project<Row<int,int>>(converted.As("amount"), Sql.Value(19).As("marker"));
        var source = Sql.Select(projection).From(child).OrderBy(key.Asc());

        // These are the inputs a metadata reader supplies. The relation and slot deliberately
        // differ from those allocated by the runtime builders.
        var type = Metadata(SqlTypes.Int32.Descriptor);
        var table = new TableNode(new(-71), new(["child"]), null, [new(["id"], true, true)]);
        var id = new ColumnNode(table.Relation, new(["id"]), type);
        var amount = new ColumnNode(table.Relation, new(["amount"]), type, "cast.int32.checked");
        ImmutableArray<ProjectionItem> items = [new(amount, "amount", type), new(new ParameterNode(new(-29), type), "marker", type)];
        var input = SqlSemanticBuilder.From(SqlSemanticBuilder.SelectProjection(items), table);
        var sorted = SqlSemanticBuilder.OrderBy(input, [new(id, SortDirection.Ascending, NullOrder.Unspecified) { Type = type }]);
        var mapping = ClrTypeIdentity.FromRuntime(typeof(Row<int,int>)).CanonicalName;
        var required = SqlSemanticBuilder.NestedRow(items, mapping, null);
        var optional = Nested.Optional(projection, key);
        var optionalType = Metadata(optional.TypeDescriptor);
        var keyed = SqlSemanticBuilder.OptionalRow(items, optionalType, table, id, mapping);
        var allNull = SqlSemanticBuilder.OptionalRow(items, optionalType, null, null, mapping);
        var options = new NestedOptions(4096, 16, 8);
        var collect = SqlSemanticBuilder.NestedCollection(sorted, items, mapping, options.Budget, true);
        var multiset = SqlSemanticBuilder.NestedCollection(input, items, mapping, options.Budget, false);

        Check(required.Shape, NestedPresencePolicy.Required);
        Check(keyed.Shape, NestedPresencePolicy.Key);
        Check(allNull.Shape, NestedPresencePolicy.AllNull);
        Check(collect.Shape, NestedPresencePolicy.Required);
        Check(multiset.Shape, NestedPresencePolicy.Required);
        Require(keyed.Shape.Id != allNull.Shape.Id && collect.Shape.Budget == options.Budget &&
            collect.Shape.Id != SqlSemanticBuilder.NestedCollection(sorted, items, mapping, null, true).Shape.Id &&
            collect is { Ordered: true, Order.Length: 1 } && multiset is { Ordered: false, Order.Length: 0 },
            "Nested portable structural policies and budgets.");
        Reject("KORM-NESTED-001", () => SqlSemanticBuilder.OptionalRow(items, optionalType, table,
            id with { Relation = new(-72) }, mapping));
        Reject("KORM-NESTED-004", () => SqlSemanticBuilder.NestedCollection(input, items, mapping, null, true));

        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = ExpansionFixtureProfiles.For(family) with { Rules = new Rules() };
            Compare(Nested.Row(projection), required, profile, child, table);
            Compare(optional, keyed, profile, child, table);
            Compare(Nested.NullOnAllNull(projection), allNull, profile, child, table);
            Compare(Nested.Collect(source, options), collect, profile);
            Compare(Nested.Multiset(Sql.Select(projection).From(child), options), multiset, profile);
        }
    }

    private static void Check(NestedShapeDescriptor shape, NestedPresencePolicy presence)
    {
        Require(shape.Presence == presence && shape.RowColumns.All(c => c.Type.RuntimeClrType is null) &&
            shape.RowMembers.All(m => m.LogicalType.RuntimeClrType is null) &&
            shape.JsonMembers is [{ ConversionId: "cast.int32.checked" }, { ConversionId: null }] &&
            shape.JsonMembers.All(m => m.LogicalType.RuntimeClrType is null), "Metadata-only nested recipe layout.");
        if (presence != NestedPresencePolicy.Required)
            Require(shape.RowColumns[0].Type.Id.Value == "int64" &&
                shape.RowColumns[1].Type.Nullability == SqlNullability.Nullable &&
                shape.RowMembers[0].LogicalType.Nullability == SqlNullability.NonNull, "Physical presence and logical payload.");
    }

    private static void Compare<T>(Field<T> runtime, SqlNode portable, SqlProfile profile, Table? relation = null, TableNode? table = null)
    {
        var runtimeQuery = Sql.Select(runtime.As("nested"));
        if (relation is not null) runtimeQuery = runtimeQuery.From(relation);
        var bound = SqlRenderer.RenderAndBind(runtimeQuery, profile);
        var original = bound.Template;
        Require(original.Parameters.Length > 0, "The runtime binding must retain the captured marker.");

        var resultType = Metadata(runtime.TypeDescriptor);
        var declaration = ResultShape.Flat([new(0, "nested", resultType)]);
        var select = SqlSemanticBuilder.SelectProjection([new(portable, "nested", resultType)]);
        if (table is not null) select = SqlSemanticBuilder.From(select, table);
        // Supply only the declared shape at the typed renderer boundary. The metadata
        // recipe constructs no CLR fields and has no runtime parameter sidecar.
        var query = new Query<T>(new Projection<T>(declaration, []), select, ParameterValues.Empty);
        var result = SqlRenderer.Render(query, profile);
        Require(original.Id == result.Id && original.Sql == result.Sql &&
            original.AppliedRuleIds.SequenceEqual(result.AppliedRuleIds), $"Normalized {portable.Kind} template on {profile.Family}.");
        Require(original.Parameters.All(p => p.Slot == original.Parameters[0].Slot && p.Slot != new SlotId(-29)) &&
            result.Parameters.All(p => p.Slot == new SlotId(-29) && p.Type.RuntimeClrType is null) &&
            original.Parameters.Select(p => p with { Slot = new(-29) }).SequenceEqual(result.Parameters), "Ordered physical occurrences.");
        Require(original.Result.Columns.SequenceEqual(result.Result.Columns) &&
            original.Result.Columns.All(c => c.Type.RuntimeClrType is not null) &&
            result.Result.Columns.All(c => c.Type.RuntimeClrType is null), "Physical layout and descriptor carrier.");
        var left = original.Result.Members.Single();
        var right = result.Result.Members.Single();
        Require(left with { Nested = null } == right with { Nested = null } && left.Nested is { } expected &&
            right.Nested is { } actual && expected.Id == actual.Id && expected.Presence == actual.Presence &&
            expected.MappingId == actual.MappingId && expected.Budget == actual.Budget &&
            expected.RowColumns.SequenceEqual(actual.RowColumns) && expected.RowMembers.SequenceEqual(actual.RowMembers) &&
            expected.JsonMembers.SequenceEqual(actual.JsonMembers), "Logical and JSON layouts after lowering.");
    }

    private static SqlTypeDescriptor Metadata(SqlTypeDescriptor source) =>
        SqlTypeDescriptor.FromMetadata(source.Id, new(source.ClrIdentity.CanonicalName), source.Nullability, source.Facets);

    private static void Reject(string code, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }
}
