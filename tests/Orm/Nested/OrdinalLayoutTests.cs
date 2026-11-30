using System.Collections.Immutable;
using Korda.Orm;

internal static class OrdinalLayoutTests
{
    internal static void Run()
    {
        var child = Table.Define(Sql.Name("child"), [new(["id"], true, true)]);
        var id = child.Column("id", SqlTypes.Int64);
        var name = child.Column("name", SqlTypes.NullableText);
        var number = child.Column("number", SqlTypes.Int32, "cast.int32.checked");
        var row = Sql.Project<Row<string?, int>>(name, number);
        var optional = Nested.Optional(row, id);
        Program.Reject("KORM-NESTED-001", () => Nested.Optional(row, name));
        Program.Reject("KORM-NESTED-001", () => Nested.Optional(row, child.As("other").Column("id", SqlTypes.Int64)));
        var none = NestedRow<string?>.None;
        var some = NestedRow<string?>.Some(null);
        Program.Check(!none.HasValue && some.HasValue && some.Value == null, "An absent row differs from a present null value.");
        Program.Check(!NestedJsonCells.Presence(0, "address") && NestedJsonCells.Presence(1, "address"), "Valid discriminator.");
        foreach (long? invalid in new long?[] { -1, 2, null })
            Program.Reject("KORM-NESTED-002", () => NestedJsonCells.Presence(invalid, "address"));

        var children = Nested.Collect(Sql.Select(number).From(child).OrderBy(id.Asc()), new(4096, 16, 8));
        var projection = Sql.Project<object>(id, optional.As("address"), children.As("numbers"));
        var query = Sql.Select(projection).From(child);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = new SqlProfile(family, new Version(1,0), new Version(2,0), PlaceholderStyle.Named,
                ImmutableDictionary<string,string>.Empty);
            var lowered = (SelectNode)NestedLowering.Lower(query.Node, profile);
            var expected = new[] {"id", "__korda_n0_p", "__korda_n0_c0", "__korda_n0_c1", "__korda_n1_c0"};
            var shape = lowered.NestedResult!;
            Program.Check(lowered.Projection.Select(i => i.Alias).SequenceEqual(expected) &&
                shape.Columns.Select(c => c.Alias).SequenceEqual(expected), "Flattened SQL ordinals and aliases " + family);
            Program.Check(shape.Members is [{FirstOrdinal:0}, {Kind:ResultMemberKind.OptionalRow, FirstOrdinal:1, Width:3},
                {Kind:ResultMemberKind.Collection, FirstOrdinal:4, Width:1}], "Logical members " + family);
            var nested = shape.Members[1].Nested!;
            Program.Check(nested.RowMembers is [{FirstOrdinal:1}, {FirstOrdinal:2, LogicalType.Nullability:SqlNullability.NonNull}]
                && nested.JsonMembers is [{CellIndex:0}, {CellIndex:1, ConversionId:"cast.int32.checked"}]
                && nested.RowColumns[2] is {Ordinal:2, Type.Nullability:SqlNullability.Nullable, ConversionId:"cast.int32.checked"},
                "Relative ordinals and logical/physical nullability.");
            Program.Check(lowered.Projection[1].Expression is CastNode {ResultType.Id.Value:"int64",
                Value:CaseNode {Branches:[{Test:NullTestNode {Expression:ColumnNode {Name.Segments:["id"]}}}]}},
                "Presence must test the proven key and cast the discriminator.");
            var typeId = family == DatabaseFamily.PostgreSql ? "pg.jsonb" : family == DatabaseFamily.MySql ? "json" : "text";
            Program.Check(shape.Columns[4] is {ConversionId:"nested.payload.utf8"} transport &&
                transport.Type.Id.Value == typeId && transport.Type.ClrType == typeof(ReadOnlyMemory<byte>) &&
                shape.Members[2].Nested!.Budget == new NestedBudget(4096,16,8), "Profile-specific collection transport.");

            var returning = Sql.DeleteFrom(child).AllRows().Returning(Sql.Project<object>(optional.As("address")));
            var deleted = (DeleteNode)NestedLowering.Lower(returning.Node, profile);
            Program.Check(deleted.Returning?.NestedResult?.Members is [{Kind:ResultMemberKind.OptionalRow, Width:3}],
                "Returning projection carries logical child metadata.");
            var set = (SetNode)NestedLowering.Lower(query.UnionAll(query).Node, profile);
            Program.Check(set.Left is SelectNode {NestedResult.Columns.Length:5} && set.Right is SelectNode {NestedResult.Columns.Length:5},
                "Both set operands must project the same physical width.");
            var bad = Sql.Select(Sql.Project<object>(id.As("__korda_n0_p"), optional.As("child"))).From(child);
            Program.Reject("KORM-SCOPE-002", () => NestedLowering.Lower(bad.Node, profile));
        }
    }
}
