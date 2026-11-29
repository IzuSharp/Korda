using Korda.Orm;

internal static partial class Program
{
    private static void ConstructorCases()
    {
        var captured = Sql.Value(31L);
        var row = Sql.InsertInto(Books).Columns(Id).Values(captured);
        var source = row.AsInsert();
        Check(ReferenceEquals(source.Node, row.Node) && ReferenceEquals(source.Captured, row.Captured));

        var pending = Sql.InsertInto(Books).NewRecord().Set(Id, captured);
        var materialized = pending.AsInsert();
        Check(((InsertNode)materialized.Node).Source is ValuesSource { Rows: [[var item]] } && ReferenceEquals(item, captured.Node));
        var empty = Sql.InsertInto(Books).NewRecord();
        Fail("KORM-QUERY-002", () => empty.AsInsert());

        var arbiter = source.OnConflict(Id);
        var stage = arbiter.BeginUpdate();
        Fail("KORM-QUERY-002", () => stage.AsInsert());
        var replacement = Sql.Value(4L);
        var direct = arbiter.DoUpdate(Sql.Set(Sku, replacement));
        var staged = stage.Set(Sku, replacement).AsInsert();
        Check(((InsertNode)staged.Node).Conflict!.Assignments[0].Value == replacement.Node &&
              ((InsertNode)direct.Node).Conflict!.Assignments[0].Value == replacement.Node);
        var options = arbiter.ConflictOptions();
        Check(((InsertNode)options.AsInsert().Node).Conflict is null);
        var ignored = options.OnDuplicateKeyIgnore(true).AsInsert();
        Check(((InsertNode)ignored.Node).Conflict is { Action: ConflictAction.DoNothing, Assignments.Length: 0 });
        Check(((InsertNode)source.Node).Conflict is null);

        var selected = source.SourceOptions().WithDefaultValues(true);
        Check(selected.AsInsert().GetDefaultValues() && !source.GetDefaultValues());
        var restored = selected.WithDefaultValues(false).AsInsert();
        Check(((InsertNode)restored.Node).Source is ValuesSource { Rows: [[var saved]] } && ReferenceEquals(saved, captured.Node));
        var applied = source.WithDefaultValues(true);
        Check(applied.GetDefaultValues() && ((InsertNode)applied.WithDefaultValues(false).Node).Source is null);

        var field = MutationField.From(captured);
        Check(field.Type == SqlTypes.Int64.Descriptor && ReferenceEquals(field.AsField(SqlTypes.Int64).Node, captured.Node));
        Fail("KORM-QUERY-002", () => field.AsField(SqlTypes.Int32));
        IField[] input = [captured, replacement];
        var values = MutationRow.From(input);
        input[0] = replacement;
        Check(values.Fields is [var first, var second] &&
              first.AsField(SqlTypes.Int64).Node == captured.Node && second.AsField(SqlTypes.Int64).Node == replacement.Node);
        var sort = MutationSort.From(captured.Desc(NullOrder.Last));
        Check(sort.Field.Type == SqlTypes.Int64.Descriptor && sort.Field.AsField(SqlTypes.Int64).Node == captured.Node &&
              sort.Direction == SortDirection.Descending && sort.Nulls == NullOrder.Last);
    }

    private static void ModelCases()
    {
        static Param<long> Slot(Field<long> f) => new(((ParameterNode)f.Node).Slot, "test", SqlTypes.Int64);
        var first = Sql.Value(3L, SqlTypes.Int64);
        var second = Sql.Value(7L, SqlTypes.Int64);
        var replacement = Sql.Value(9L, SqlTypes.Int64);
        var command = Sql.InsertInto(Books).Columns(Id, Sku).Values(first, second).AsInsert();
        Check(command.GetWith() is null);
        var declaration = Sql.Cte("sample", Sql.Select(replacement));
        var with = Sql.WithRecursive(declaration).InsertInto(Books).Columns(Id).Values(first).AsInsert();
        var prefix = with.GetWith()!;
        Check(prefix.GetRecursive() && prefix.GetCommonTableExpressions().Length == 1);
        var replay = prefix.InsertInto(Books).Columns(Id).Values(second).AsInsert();
        Check(replay.Captured.GetCaptured(Slot(replacement)).Value == 9);
        Fail("KORM-BIND-001", () => replay.Captured.GetCaptured(Slot(first)));
        var columns = command.GetColumns();
        var reordered = command.WithColumns([columns[1], columns[0]]);
        var cells = reordered.GetValues()[0].Fields;
        Check(cells[0].AsField(SqlTypes.Int64).Node == second.Node && cells[1].AsField(SqlTypes.Int64).Node == first.Node);
        var drop = command.WithColumns([columns[1]]);
        Check(drop.Captured.GetCaptured(Slot(second)).Value == 7);
        Fail("KORM-BIND-001", () => drop.Captured.GetCaptured(Slot(first)));
        var replaced = command.WithValues([MutationRow.From(replacement, second)]);
        Fail("KORM-BIND-001", () => replaced.Captured.GetCaptured(Slot(first)));
        Check(command.Captured.GetCaptured(Slot(first)).Value == 3);
        var options = command.SourceOptions().WithDefaultValues(true);
        Check(options.AsInsert().GetDefaultValues() && options.GetDefaultValues());
        Fail("KORM-BIND-001", () => options.AsInsert().Captured.GetCaptured(Slot(second)));
        Check(options.WithDefaultValues(false).AsInsert().Captured.GetCaptured(Slot(first)).Value == 3);
        var query = Sql.Select(replacement, second);
        var declared = Sql.ResultQuery(new Leaf(DatabaseFamily.Sqlite).Profile, "SELECT {0} AS id, {1} AS sku",
            Sql.Project<Korda.Orm.Row<long,long>>(Id,Sku), SqlTemplatePart.From(replacement),SqlTemplatePart.From(second));
        var external = command.WithSelect(MutationSelect.From(declared)).GetSelect()!;
        Check(external.Aliases.SequenceEqual(["id","sku"]) && external.Fields.All(f => f.Type == SqlTypes.Int64.Descriptor));
        Check(external.Captured.GetCaptured(Slot(replacement)).Value == 9);
        var selected = command.WithSelect(MutationSelect.From(query));
        Check(selected.GetSelect()!.Fields.Length == 2);
        Fail("KORM-BIND-001", () => selected.Captured.GetCaptured(Slot(first)));
        Check(selected.WithSelect(null).GetSelect() is null);
        Fail("KORM-QUERY-002", () => command.WithSelect(MutationSelect.From(Sql.Select(first))));
        var triggered = command.OnConflict(Id).Where(Id.Eq(first)).BeginUpdate().Set(Sku, second).Where(Sku.Eq(replacement));
        var arbiter = triggered.ConflictOptions();
        Check(arbiter.GetOnDuplicateKeyUpdate() && !arbiter.GetOnDuplicateKeyIgnore());
        Check(arbiter.GetOnConflict().Single().ColumnName!.Segments[0] == "id");
        Check(arbiter.GetUpdateSet()[0].Targets[0].ColumnName!.Segments[0] == "sku");
        Fail("KORM-BIND-001", () => arbiter.GetOnConflictWhere()!.Captured.GetCaptured(Slot(replacement)));
        Check(arbiter.WithUpdateWhere(null).WithUpdateSet([MutationAssignment.From(Sql.Set(Price, first))]).GetUpdateSet().Length == 1);
        var cleared = arbiter.WithUpdateWhere(null).AsInsert();
        Fail("KORM-BIND-001", () => cleared.Captured.GetCaptured(Slot(replacement)));
        var converted = Books.Column("price", SqlTypes.Int64, "price-key");
        Check(Sql.Excluded(converted).GetExcludedField().Node is ColumnNode { ConversionId: "price-key" });
        Check(Sql.Excluded(Sku).WithExcludedField(converted).GetExcludedField().Node == converted.Node);

        var update = Sql.Update(Books).Set(Sku, first).Where(Id.Eq(second)).From(Incoming)
            .OrderBy(replacement.Desc(NullOrder.Last)).Limit(first);
        Check(update.GetTable().Id == Books.Id && update.GetFrom()[0].Id == Incoming.Id);
        var blank = update.WithWhere(null).WithOrderBy([]).WithLimit(null);
        Fail("KORM-QUERY-003", () => DmlValidator.Validate(blank.Node, [], "Update"));
        Fail("KORM-BIND-001", () => blank.Captured.GetCaptured(Slot(second)));
        Check(blank.Captured.GetCaptured(Slot(first)).Value == 3);
        var sort = MutationSort.From(replacement.Desc(NullOrder.Last));
        Check(sort.Nulls == NullOrder.Last && sort.Field.Type == SqlTypes.Int64.Descriptor &&
            sort.Field.AsField(SqlTypes.Int64).Node == replacement.Node && replaced.GetValues()[0].Fields.Length == 2);
        var changed = update.WithOrderBy(update.GetOrderBy()).WithLimit(MutationField.From(second))
            .WithSet([MutationAssignment.From(Sql.Set(Price, replacement))]);
        Check(changed.GetOrderBy()[0].Nulls == NullOrder.Last && changed.GetSet()[0].Targets[0].ColumnName!.Segments[0] == "price");
        var directAssignment = changed.GetSet().Single();
        Check(!directAssignment.UsesSelect && directAssignment.Select is null &&
            directAssignment.Values.Single().AsField(SqlTypes.Int64).Node == replacement.Node &&
            directAssignment.Values.Single().ColumnName is null && sort.Direction == SortDirection.Descending);
        var assignedQuery = Sql.Update(Books).Set(Sql.Row(Id, Sku),
            Sql.Select(replacement.As("first"), second.As("second"))).GetSet().Single();
        Check(assignedQuery.UsesSelect && assignedQuery.Values.IsEmpty && assignedQuery.Select is { } rhs &&
            rhs.Aliases.SequenceEqual(["first", "second"]) && assignedQuery.Targets.Length == 2 &&
            rhs.Fields[0].Captured.GetCaptured(Slot(replacement)).Value == 9);
        DmlValidator.Validate(changed.Node, [], "Update");
        var returned = update.Returning(Sql.Project<long>(replacement));
        var body = returned.GetUpdate();
        Check(body.GetOrderBy().Length == 1 && returned.GetReturning().Shape.Columns.Length == 1);
        var changedReturning = returned.WithUpdate(blank.AllRows()).WithReturning(Sql.Project<long>(Sku));
        Fail("KORM-BIND-001", () => changedReturning.Captured.GetCaptured(Slot(replacement)));
        Fail("KORM-QUERY-002", () => returned.GetDelete());
        var delete = Sql.DeleteFrom(Books).Where(Id.Eq(first)).Using(Incoming).OrderBy(Sku.Asc()).Limit(second);
        var d = delete.WithUsing([]).WithWhere(delete.GetWhere()).WithOrderBy(delete.GetOrderBy()).WithLimit(null);
        Check(d.GetFrom().Id == Books.Id && d.GetUsing().IsEmpty);
        DmlValidator.Validate(d.Node, [], "Delete");
        Fail("KORM-BIND-001", () => d.Captured.GetCaptured(Slot(second)));

        var merge = Sql.MergeInto(Books).Using(Incoming).On(Id.Eq(SourceId))
            .WhenMatched(Id.Eq(first)).ThenUpdate(Sql.Set(Price, second))
            .WhenNotMatchedByTarget().ThenInsert(Id).Values(SourceId)
            .WhenNotMatchedBySource().ThenDelete();
        Check(merge.GetInto().Id == Books.Id && merge.GetUsing().Id == Incoming.Id);
        var existing = merge.GetWhenMatched()[0];
        Check(existing.GetUpdateSet()[0].Values[0].AsField(SqlTypes.Int64).Node == second.Node);
        var m = merge.WithWhenMatched([existing.WithDelete(true).WithWhere(null)]);
        DmlValidator.Validate(m.Node, [], "Merge");
        Check(m.GetWhenMatched()[0].GetDelete() && m.GetWhenNotMatchedBySource()[0].GetDelete());
        Fail("KORM-BIND-001", () => m.Captured.GetCaptured(Slot(first)));
        Fail("KORM-BIND-001", () => m.Captured.GetCaptured(Slot(second)));
        var projectedMerge = merge.Returning(Sql.Project<long>(replacement));
        var bodyOnly = projectedMerge.GetMerge();
        Check(bodyOnly.GetWhenMatched().Length == 1 && bodyOnly.Captured.GetCaptured(Slot(first)).Value == 3);
        Fail("KORM-BIND-001", () => bodyOnly.Captured.GetCaptured(Slot(replacement)));
        var replacedBody = projectedMerge.WithMerge(m);
        Check(replacedBody.Captured.GetCaptured(Slot(replacement)).Value == 9 && replacedBody.GetMerge().GetWhenMatched()[0].GetDelete());
        Fail("KORM-BIND-001", () => replacedBody.Captured.GetCaptured(Slot(first)));
        Fail("KORM-QUERY-002", () => command.Returning(Sql.Project<long>(replacement)).GetMerge());
        var absent = merge.GetWhenNotMatched()[0];
        var repl = absent.WithValues([MutationRow.From(replacement)]);
        var newMerge = merge.WithWhenNotMatched([repl]);
        Check(newMerge.GetWhenNotMatched()[0].GetValues()[0].Fields[0].AsField(SqlTypes.Int64).Node == replacement.Node);
        Check(newMerge.Merge.Clauses.Select(c => c.Match).SequenceEqual(merge.Merge.Clauses.Select(c => c.Match)));
        Fail("KORM-QUERY-002", () => merge.WithWhenMatched([absent]));
        Fail("KORM-QUERY-002", () => merge.WithWhenMatched([existing.WithDelete(false)]));
        Check(merge.WithWhenMatched([existing.WithDelete(false).WithUpdateSet(existing.GetUpdateSet())]).GetWhenMatched()[0].GetUpdateSet().Length == 1);
    }
}
