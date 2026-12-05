using Korda.Orm;
using Korda.Orm.Compilation;

internal static partial class Program
{
    private static void Windows()
    {
        var table = TableNamed("events");
        var id = table.Column("id", SqlTypes.Int32);
        var group = table.Column("category", SqlTypes.Text);
        var simple = Sql.Window().PartitionBy(group).OrderBy(id.Asc());
        var ranked = Sql.RowNumber().Over(simple);
        var query = Sql.Select(ranked).From(table).OrderBy(id.Desc());
        QueryValidator.Validate(query.Node);
        Require(ranked.Node is OverNode { WindowName: null, InlineWindow: { Partition.Length: 1, Order.Length: 1 } },
            "ROW_NUMBER needs a separate window ordering.");
        Reject("KORM-QUERY-004", () => QueryValidator.Validate(Sql.Select(Sql.Rank()).Node));
        Reject("KORM-QUERY-004", () => id.Over(simple));
        Reject("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(id).From(table).Where(ranked.Gt(1L)).Node));
        var rows = simple.RowsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow);
        var groups = simple.GroupsBetween(WindowBound.CurrentRow, WindowBound.CurrentRow);
        var excludeTies = groups.Exclude(WindowExclusion.Ties);
        var excludedGroup = groups.Exclude(WindowExclusion.Group);
        var sum = Sql.Sum(id).Over(excludeTies);
        Require(sum.Node is OverNode { ConversionId: "aggregate.int-sum.decimal", InlineWindow.Frame.Exclusion: WindowExclusion.Ties }
            && excludedGroup.Node.Frame!.Exclusion == WindowExclusion.Group && groups.Node.Frame!.Exclusion is null,
            "Windowed SUM must retain its read conversion and distinct frame policies.");
        Require(excludeTies.RowsBetween(WindowBound.Preceding(1), WindowBound.Preceding(2)).Node.Frame is
            { Exclusion: null, Start.Offset: 1, End.Offset: 2 }, "Frame replacement resets exclusion; same-kind reversed offsets are legal.");
        Require(rows.Node.Frame is { Unit: WindowFrameUnit.Rows, Start.Kind: WindowBoundKind.Preceding, End.Kind: WindowBoundKind.CurrentRow },
            "Rolling row bounds changed.");
        Reject("KORM-QUERY-004", () => simple.Exclude(WindowExclusion.CurrentRow));
        Reject("KORM-QUERY-004", () => Sql.Window().GroupsBetween(WindowBound.CurrentRow, WindowBound.CurrentRow));
        Reject("KORM-QUERY-004", () => Sql.Rank().Over(rows));
        Reject("KORM-QUERY-004", () => simple.RowsBetween(WindowBound.Following(0), WindowBound.CurrentRow));
        Reject("KORM-QUERY-004", () => simple.RowsBetween(WindowBound.UnboundedFollowing, WindowBound.UnboundedFollowing));
        Reject("KORM-QUERY-004", () => WindowBound.Preceding(-1));
        Reject("KORM-QUERY-004", () => simple.OrderBy(group.Asc()).RangeBetween(WindowBound.Preceding(1), WindowBound.CurrentRow));
        Reject("KORM-QUERY-004", () => simple.OrderBy(id.Asc(), id.Desc()).RangeBetween(WindowBound.Preceding(1), WindowBound.CurrentRow));
        Require(simple.RangeBetween(WindowBound.Preceding(0), WindowBound.CurrentRow).Node.Frame!.Start.Kind == WindowBoundKind.Preceding,
            "A literal zero preceding offset keeps its spelling.");
        Reject("KORM-QUERY-004", () => simple.RangeBetween(WindowBound.Preceding(0), WindowBound.CurrentRow).OrderBy());
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = Profile(family);
            foreach (var (node, path) in new[] { (groups.Node, "Window.Frame.Unit"),
                (rows.Exclude(WindowExclusion.NoOthers).Node, "Window.Frame.Exclusion") })
            {
                if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                    RejectFeature(node, profile, "Window.Frame", path);
                else RelationalValidator.ValidateProfile(node, profile);
            }
        }
        var named = simple.As("parent");
        var child = Sql.Window(named).RowsBetween(WindowBound.Preceding(2), WindowBound.CurrentRow).As("child");
        var select = Sql.Select(Sql.Sum(id).Over(child)).From(table).Window(child).Window(named);
        QueryValidator.Validate(select.Node);
        var resolver = new WindowResolver(((SelectNode)select.Node).Windows);
        Require(resolver.Ordered.Select(w => w.Name).SequenceEqual(["parent","child"]) &&
            resolver.Resolve("child") is { BaseWindowName: null, Partition.Length: 1, Order.Length: 1, Frame.Start.Offset: 2 },
            "Inheritance must resolve in dependency order and supply a complete inline equivalent.");
        Reject("KORM-SCOPE-002", () => select.Window(named));
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(Sql.DenseRank().Over(named)).From(table).Node));
        var shadow = Sql.Window().OrderBy(id.Desc()).As("parent");
        QueryValidator.Validate(Sql.Select(Sql.DenseRank().Over(shadow)).From(table).Window(shadow).Node);
        var missingParent = Sql.Window(named).As("child");
        Reject("KORM-SCOPE-001", () => new WindowResolver([missingParent.Node]));
        var a = Sql.Window().As("a");
        var b = Sql.Window(a).As("b");
        Reject("KORM-SCOPE-001", () => new WindowResolver([Sql.Window(b).As("a").Node, b.Node]));
        foreach (var invalid in new[] { Sql.Window(named).OrderBy(id.Asc()), Sql.Window(named).PartitionBy(group) })
            Reject("KORM-QUERY-004", () => new WindowResolver([named.Node, invalid.As("bad").Node]));
        Reject("KORM-QUERY-004", () => new WindowResolver([child.Node, named.Node, Sql.Window(child).As("bad").Node]));
        QueryValidator.Validate(Sql.Select(Sql.Sum(Sql.Count(id)).Over(simple)).From(table).GroupBy(id, group).Node);
        Reject("KORM-QUERY-001", () => QueryValidator.Validate(Sql.Select(Sql.Sum(Sql.Count(id))).From(table).Node));

        var firstValue = SqlSemanticBuilder.Function(FunctionId.FirstValue, [id.Node], id.TypeDescriptor, null, false);
        var pending = new WindowCallNode(firstValue, null, null, NullTreatment.IgnoreNulls, WindowValueOrigin.Last,
            null, null, id.TypeDescriptor, null);
        var modified = new Field<int>(id.Type, pending, ParameterValues.Empty);
        var completed = modified.Over(rows);
        Require(completed.Node is WindowCallNode { InlineWindow.Frame.Unit: WindowFrameUnit.Rows,
            NullTreatment: NullTreatment.IgnoreNulls, Origin: WindowValueOrigin.Last }, "OVER must retain value-function modifiers.");
        QueryValidator.Validate(Sql.Select(completed).From(table).Node);
        Reject("KORM-QUERY-004", () => completed.Over(simple));
        Reject("KORM-QUERY-004", () => QueryValidator.Validate(Sql.Select(modified).From(table).Node));
        var lead = pending with { Function = firstValue with { Function = FunctionId.Lead }, Default = Number(9).Node };
        Reject("KORM-QUERY-004", () => new Field<int>(id.Type, lead, ParameterValues.Empty).Over(rows));
        var namedLead = new Field<int>(id.Type, lead, ParameterValues.Empty).Over(named);
        Require(namedLead.Node is WindowCallNode { WindowName: "parent", InlineWindow: null, Default: not null },
            "Named OVER must retain an offset/default payload.");

        var parameter = Sql.Param("offset", SqlTypes.Int64);
        var bound = WindowBound.Preceding(parameter);
        Require(!bound.IsLiteralOffset && bound.OffsetExpression is ParameterNode p && p.Slot == parameter.Id,
            "A frame parameter's identity must survive construction.");
        bool threw = false;
        try { _ = bound.Offset; } catch (InvalidOperationException) { threw = true; }
        Require(threw, "An expression bound must not expose a literal offset.");
        var frozen = CompiledSqlValues.FromCaptured(ParameterCapture.Capture(SqlTypes.Int64, 1L));
        var payload = simple.RowsBetween(WindowBound.Preceding(frozen), WindowBound.CurrentRow);
        Require(ReferenceEquals(payload.Captured, frozen.Captured), "A frozen bound must reuse its captured value.");
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = Profile(family);
            var dynamic = simple.RowsBetween(bound, WindowBound.CurrentRow);
            RelationalValidator.ValidateProfile(dynamic.Node, profile);
            if (family == DatabaseFamily.MariaDb)
                RejectFeature(dynamic.Node, Profile(family, "prepared"), "Window.Frame.ParameterTransport", "Window.Frame.Start.OffsetExpression");
            var arithmetic = simple.RowsBetween(WindowBound.Preceding(frozen.Add(1L)), WindowBound.CurrentRow);
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                RejectFeature(arithmetic.Node, profile, "Window.Frame.OffsetExpression", "Window.Frame.Start.OffsetExpression");
            else RelationalValidator.ValidateProfile(arithmetic.Node, profile);
            var variable = simple.RowsBetween(WindowBound.CurrentRow, WindowBound.Following(table.Column("delta", SqlTypes.Int64)));
            RejectFeature(variable.Node, profile, "Window.Frame.OffsetExpression", "Window.Frame.End.OffsetExpression");
        }
    }
}
