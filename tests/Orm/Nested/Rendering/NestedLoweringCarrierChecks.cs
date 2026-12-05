using System.Collections.Immutable;
using Korda.Orm;

internal static class NestedLoweringCarrierChecks
{
    internal static void Run()
    {
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = ExpansionFixtureProfiles.For(family) with { Rules = new Rules() };
            var runtime = Render(profile, metadataOnly: false);
            var portable = Render(profile, metadataOnly: true);
            Require(runtime.Id == portable.Id && runtime.Sql == portable.Sql &&
                runtime.Result.Columns.SequenceEqual(portable.Result.Columns), family + " portable layout and fingerprint");
            Require(runtime.Result.Columns.All(c => c.Type.RuntimeClrType is not null) &&
                portable.Result.Columns.All(c => c.Type.RuntimeClrType is null), family + " physical descriptor carriers");
            Require(portable.Result.Columns is [{ Type.Id.Value: "int64" }, { Type.Nullability: SqlNullability.Nullable },
                { ConversionId: "nested.payload.utf8" }] && portable.Result.Members is
                [{ Kind: ResultMemberKind.OptionalRow, Width: 2 }, { Kind: ResultMemberKind.Collection, Width: 1 }],
                family + " presence and collection physical cells");
            Require(portable.Result.Columns[0].ConversionId == (family == DatabaseFamily.MariaDb ? "mariadb.signed.int64" : null),
                family + " signed presence discriminator codec");
        }

        var sqlite = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite) with { Rules = new Rules() };
        Reject(sqlite, shape => shape with { RowColumns = [] });
        Reject(sqlite, shape => shape with { RowColumns = shape.RowColumns.SetItem(0,
            shape.RowColumns[0] with { Type = SqlTypes.Int32.Descriptor }) });
        Reject(sqlite, shape => shape with { RowColumns = shape.RowColumns.SetItem(0,
            shape.RowColumns[0] with { Type = SqlTypes.Int64.Descriptor with { Nullability = SqlNullability.Nullable } }) });
    }

    private static void Reject(SqlProfile profile, Func<NestedShapeDescriptor, NestedShapeDescriptor> alter)
    {
        try { Render(profile, true, alter); }
        catch (KordaOrmException error) when (error.Code == "KORM-NESTED-001" &&
            error.Operation == "Nested.Optional" && error.ExpressionPath == "number") { return; }
        throw new InvalidOperationException("Expected invalid presence metadata to fail during lowering.");
    }

    // Builds only the Contracts nodes needed to reach both synthetic physical columns.
    private static RenderedTemplate<object> Render(SqlProfile profile, bool metadataOnly,
        Func<NestedShapeDescriptor, NestedShapeDescriptor>? alter = null)
    {
        SqlTypeDescriptor Carrier(SqlTypeDescriptor type) => metadataOnly
            ? SqlTypeDescriptor.FromMetadata(type.Id, type.ClrIdentity, type.Nullability, type.Facets)
            : type;

        var integer = Carrier(SqlTypes.Int32.Descriptor);
        var presence = Carrier(SqlTypes.Int64.Descriptor);
        var value = new LiteralNode(new TypedLiteral.IntegerValue(7), integer);
        ImmutableArray<ProjectionItem> items = [new(value, "number", integer)];
        var member = new ResultMember("number", 0, 1, ResultMemberKind.Scalar, integer);
        ImmutableArray<NestedJsonMember> json = [new(0, "number", ResultMemberKind.Scalar, integer)];
        var budget = new NestedBudget(1000, 8, 4);
        var required = new NestedShapeDescriptor("child", [new(0, "number", integer)], [member], json,
            NestedPresencePolicy.Required, budget, "number");
        var optional = new NestedShapeDescriptor("child.all-null",
            [new(0, "presence", presence), new(1, "number", integer with { Nullability = SqlNullability.Nullable })],
            [member with { FirstOrdinal = 1 }], json, NestedPresencePolicy.AllNull, budget, "number");

        var maybe = new NestedOptionalRowNode(items, null, alter?.Invoke(optional) ?? optional);
        var bag = new NestedMultisetNode(SqlSemanticBuilder.SelectProjection(items), [], false, required);
        var maybeType = Carrier(new(new("nested.optional"), typeof(NestedRow<int>), SqlNullability.NonNull, new()));
        var bagType = Carrier(new(new("nested.collection"), typeof(ImmutableArray<int>), SqlNullability.NonNull, new()));
        var select = SqlSemanticBuilder.SelectProjection([new(maybe, "maybe", maybeType), new(bag, "bag", bagType)]);
        var declaration = ResultShape.Flat([new(0, "maybe", maybeType), new(1, "bag", bagType)]);
        var query = new Query<object>(new(declaration, []), select, ParameterValues.Empty);
        return SqlRenderer.Render(query, profile);
    }

    private static void Require(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }
}
