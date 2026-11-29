using Korda.Orm;

internal static class SelectCases
{
    internal static void Execute(DatabaseFamily family, string directory)
    {
        var profile = new FixtureWriter(family).Profile;
        var output = Sql.Project<int>(Sql.Literal(0).As("k"));
        var table = Sql.Fragment(profile, "(SELECT 1 AS k UNION ALL SELECT 2 UNION ALL SELECT 2 UNION ALL SELECT 3)")
            .AsTable("numbers", output.Shape);
        var key = table.Column("k", SqlTypes.Int32);
        var supplied = Sql.SelectQuery().From(table, key);
        var filtered = supplied.Where(key.Gt(Sql.Literal(1))).AndWhereNot(key.Eq(Sql.Literal(3)));
        Emit("select-repeat", filtered);
        Emit("select-distinct", Sql.SelectDistinct(key).From(table).Where(key.Gt(Sql.Literal(1))).AndWhereNot(key.Eq(Sql.Literal(3))));
        Emit("select-count", Sql.SelectCountLarge().From(table).Having(Sql.Count().Gt(Sql.Literal(3L, SqlTypes.Int64))).AndHaving(Sql.True()));
        Emit("select-count-empty", Sql.SelectCount().From(table).Where(Sql.False()));
        Emit("select-named-fragment", Sql.SelectFrom(profile, "(SELECT {0} AS k)", "f", output, SqlTemplatePart.From(Sql.Literal(9))));
        var named = Table.Define(Sql.Name("origin"));
        named = named.WithColumns(named.Column("k", SqlTypes.Int32));
        if (Sql.Select().From(named.As("a")).Projection.Shape.Columns.Single().Alias != "k")
            throw new InvalidOperationException("The table declaration was lost on aliasing.");
        var another = Sql.Fragment(profile, "(SELECT 1 AS m UNION ALL SELECT 2)").AsTable("extra",
            Sql.Project<int>(Sql.Literal(0).As("m")).Shape);
        var joined = Sql.SelectCount().From(new TableLike[] { table, another });
        var restored = Sql.SelectCount().WithFrom(joined.GetFrom());
        Emit("select-restored-from", restored);
        if (joined.GetFrom().JoinCount != 1 || !joined.WithFrom(Array.Empty<TableLike>()).GetFrom().IsEmpty ||
            ((SelectNode)Sql.SelectCount().AddFrom(table).AddFrom(another).Node).Joins.Length != 1)
            throw new InvalidOperationException("The FROM model lost its ordered relation group.");
        var booleans = Sql.SelectOne().Where(Sql.False()).OrWhere(Sql.True())
            .Having(Sql.True()).AndHavingNot(Sql.False()).Qualify(Sql.True()).OrQualifyNot(Sql.True());
        if (booleans.GetWhere() is null || booleans.GetHaving() is null || booleans.GetQualify() is null ||
            booleans.WithWhere(null).GetWhere() is not null || booleans.WithHaving(null).GetQualify() is null)
            throw new InvalidOperationException("Replacing a condition modified a different SQL clause.");

        var plain = supplied.WithDistinct(true);
        var keyed = plain.AddDistinctOn(key);
        var cleared = keyed.WithDistinctOn([]);
        var onlyKeys = keyed.WithDistinct(false);
        if (!plain.GetDistinct() || !cleared.GetDistinct() || onlyKeys.GetDistinct() ||
            onlyKeys.GetDistinctOn().Single().AsField(SqlTypes.Int32).Node != key.Node ||
            ((SelectNode)onlyKeys.Node).Distinct.Kind != SelectDistinctKind.On ||
            ((SelectNode)cleared.Node).Distinct.Kind != SelectDistinctKind.Distinct)
            throw new InvalidOperationException("DISTINCT and DISTINCT ON must remain independently editable.");

        var keep = Sql.Value(5, SqlTypes.Int32);
        var remove = Sql.Value(7, SqlTypes.Int32);
        var changed = Sql.Select(remove).Where(keep.Gt(Sql.Literal(0))).WithSelect(Sql.Project<int>(Sql.Literal(11)));
        var kept = ((ParameterNode)keep.Node).Slot;
        var dropped = ((ParameterNode)remove.Node).Slot;
        if (changed.Captured.GetCaptured(new Param<int>(kept, "keep", SqlTypes.Int32)).Value != 5 ||
            changed.GetWhere()!.Captured.GetCaptured(new Param<int>(kept, "keep", SqlTypes.Int32)).Value != 5)
            throw new InvalidOperationException("A surviving predicate lost its frozen value.");
        try
        {
            changed.Captured.GetCaptured(new Param<int>(dropped, "drop", SqlTypes.Int32));
            throw new InvalidOperationException("The replaced projection retained an unrelated bind slot.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-001") { }

        var expanded = Sql.Select(new ISelectFieldOrAsterisk[] { table.Asterisk(key) }).From(table)
            .AddSelect(Sql.Literal(44).As("c")).GetQuery();
        if (!expanded.Projection.Shape.Columns.Select(c => c.Alias).SequenceEqual(["k", "c"]) || supplied.GetSelect().Length != 1)
            throw new InvalidOperationException("Appending a projection changed the original query.");

        void Emit<T>(string name, Query<T> query)
        {
            QueryValidator.Validate(query.Node);
            var writer = new FixtureWriter(family);
            writer.Visit(query.Node, 0);
            File.WriteAllText(Path.Combine(directory, name + ".sql"), writer.ToString());
        }
    }
}
