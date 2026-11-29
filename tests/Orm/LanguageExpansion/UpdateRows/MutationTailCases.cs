using Korda.Orm;
using Korda.Orm.Compilation;

internal static partial class Program
{
    private static void VerifyMutationTail(string path, DatabaseFamily family)
    {
        var items = Table.Define(new(["tail_books"]), [new(["category", "id"], true, true)]);
        var category = items.Column("category", SqlTypes.Int64);
        var id = items.Column("id", SqlTypes.Int64);
        var score = items.Column("score", SqlTypes.NullableInt64);
        var mark = items.Column("mark", SqlTypes.Int64);
        var batches = Table.Define(new(["tail_batch"]));
        var other = batches.Column("category", SqlTypes.Int64);
        var slot = new Param<int>("count", SqlTypes.Int32);
        var start = Sql.Update(items).Set(mark, Sql.Literal(70L, SqlTypes.Int64));
        var sort = new[] { score.Asc(NullOrder.Last), id.Asc() };
        var update = start.AllRows().OrderBy(sort).Limit(slot);
        sort[0] = category.Desc();
        var writer = Emit("tail-update", update);
        var occurrence = writer.Occurrences.Single();
        Check(occurrence.Slot == slot.Id && occurrence.Constraint == ParameterValueConstraint.NonNegativeInt32);
        var template = new RenderedMutationTemplate(new("update-limit"), writer.Text, writer.Profile, [occurrence]);
        template.Bind(ParameterValues.Empty.With(slot, 0));
        Fail("KORM-BIND-005", () => template.Bind(ParameterValues.Empty.With(slot, -1)));
        Fail("KORM-BIND-002", () => new RenderedMutationTemplate(new("invalid-limit"), writer.Text, writer.Profile,
            [occurrence with { Constraint = ParameterValueConstraint.NonNegativeInt64 }]));
        var delete = Sql.DeleteFrom(items).AllRows().OrderBy(score.Asc(NullOrder.Last)).AddOrderBy(id.Asc())
            .Limit(Sql.Literal(1L, SqlTypes.Int64));
        Emit("tail-delete", delete);
        var longSlot = new Param<long>("n", SqlTypes.Int64);
        Check(Emit("tail-long", delete.Limit(longSlot)).Occurrences.Single().Constraint == ParameterValueConstraint.NonNegativeInt64);
        var previous = ((UpdateNode)update.Node).OrderBy;
        Check(previous.Length == 2 && previous[0].Expression == score.Node);
        Check(((UpdateNode)update.OrderBy(id.Asc()).Node).OrderBy.Length == 1);
        Fail("KORM-QUERY-003", () => Emit("guard", start.Limit(1)));
        Fail("KORM-SCOPE-001", () => Emit("scope", start.AllRows().OrderBy(other.Asc()).Limit(1)));
        Fail("KORM-QUERY-002", () => start.Limit(items.Column("n", SqlTypes.Int32)));
        bool failed = false;
        try { start.Limit(-1); } catch (ArgumentOutOfRangeException) { failed = true; }
        Check(failed);
        var calls = 0;
        var counting = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, value => { calls++; return value; });
        var token = ParameterCapture.NonNegativeInt32(counting, 2, "count");
        var replay = CompiledSqlReplay.Limit(update, token);
        var replaySlot = (ParameterNode)((UpdateNode)replay.Node).Limit!;
        Check(calls == 1 && replay.Captured.GetCaptured(new Param<int>(replaySlot.Slot, "limit", counting)).Value == 2);
        Fail("KORM-BIND-001", () => CompiledSqlReplay.Limit(update, default(CapturedParameter<int>)));
        var joined = Sql.DeleteFrom(items).Using(batches).Where(category.Eq(other)).OrderBy(id.Asc(), category.Asc())
            .Limit(Sql.Literal(2, SqlTypes.Int32));
        if (family == DatabaseFamily.Sqlite) Fail("KORM-DIALECT-001", () => Emit("joined", joined));
        else Emit("tail-joined", joined);
        var ordinal = delete.OrderByOrdinal(1);
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            Fail("KORM-DIALECT-001", () => Emit("ordinal-delete", ordinal));
        else Emit("ordinal-delete", ordinal);
        if (family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite)
            Fail("KORM-DIALECT-001", () => Emit("no-limit", start.AllRows().OrderBy(id.Asc())));
        if (family == DatabaseFamily.PostgreSql)
        {
            var physical = Table.Define(new(["tail_books"]));
            var fallback = Sql.DeleteFrom(physical).AllRows().OrderBy(physical.Column("id", SqlTypes.Int64).Asc()).Limit(1);
            var text = Emit("tail-system", fallback).Text;
            Check(text.Contains("tableoid", StringComparison.Ordinal) && text.Contains("ctid", StringComparison.Ordinal));
        }
        if (family == DatabaseFamily.Sqlite)
            Fail("KORM-DIALECT-001", () => Emit("unsafe-rowid", Sql.DeleteFrom(Table.Define(new(["tail_books"]))).AllRows().Limit(1)));

        LeafWriter Emit(string label, Mutation command)
        {
            DmlValidator.Validate(command.Node, [], "Mutation");
            var leaf = new LeafWriter(family);
            leaf.Register(items);
            leaf.Register(batches);
            if (command.Node is DeleteNode d && d.Target.Relation != items.Id) leaf.Register(TableReference(d.Target));
            MutationStatementRenderer.Write(command.Node, leaf);
            File.WriteAllText(Path.Combine(path, label + ".sql"), leaf.Text);
            return leaf;
        }
        static Table TableReference(TableNode table) => new(table.Relation, table.Name, table.Alias, table.Keys);
    }
}
