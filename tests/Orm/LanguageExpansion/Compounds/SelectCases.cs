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
        Emit("select-aliased-start", Sql.Select().From(table, key));
        Emit("select-table-start", Sql.SelectQuery(table, key));
        var filtered = supplied.Where(key.Gt(Sql.Literal(1))).AndWhereNot(key.Eq(Sql.Literal(3)));
        Emit("select-repeat", filtered);
        Emit("select-distinct", Sql.SelectDistinct(key).From(table).Where(key.Gt(Sql.Literal(1))).AndWhereNot(key.Eq(Sql.Literal(3))));
        Emit("select-count", Sql.SelectCountLarge().From(table).Having(Sql.Count().Gt(Sql.Literal(3L, SqlTypes.Int64))).AndHaving(Sql.True()));
        Emit("select-count-empty", Sql.SelectCount().From(table).Where(Sql.False()));
        Emit("select-named-fragment", Sql.SelectFrom(profile, "(SELECT {0} AS k)", "f", output, SqlTemplatePart.From(Sql.Literal(9))));
        var hinted = Sql.SelectDistinct(key).From(table).Hint(profile, "/* earlier */")
            .Hint(profile, "/*+ final */").OrderBy(key.Asc()).Option(profile, "LIMIT 0").Option(profile, "LIMIT 2");
        Emit("select-hint-option", hinted);
        var rendered = File.ReadAllText(Path.Combine(directory, "select-hint-option.sql"));
        if (!rendered.StartsWith("SELECT /*+ final */ DISTINCT ", StringComparison.Ordinal) ||
            !rendered.EndsWith(" LIMIT 2", StringComparison.Ordinal))
            throw new InvalidOperationException("SELECT hint or terminal option changed its owning clause.");
        var oneRow = Sql.SelectOne().Option(profile, "LIMIT 0");
        Emit("select-local-option", oneRow.UnionAll(Sql.SelectOne()));
        Emit("select-set-option", Sql.SelectOne().UnionAll(Sql.SelectOne()).Option(profile, "LIMIT 1"));
        Emit("select-cleared-modifiers", oneRow.Hint(profile, "/* old */").Hint(profile, null).Option(profile, " "));
        try
        {
            var other = new FixtureWriter(family == DatabaseFamily.Sqlite ? DatabaseFamily.PostgreSql : DatabaseFamily.Sqlite);
            other.Visit(hinted.Node, 0);
            throw new InvalidOperationException("A SELECT modifier crossed its declared profile.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001") { }
        try
        {
            Sql.SelectOne().Option(profile, "INTO unexpected");
            throw new InvalidOperationException("A result-producing query accepted a data-changing option.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-QUERY-002") { }
        foreach (var bad in new[] { ", 2 AS extra", "UNION SELECT 9", "FOR JSON AUTO", "LIMIT 1; SELECT 3" })
        {
            try
            {
                Sql.SelectOne().Option(profile, bad);
                throw new InvalidOperationException("A query option changed the result or statement boundary.");
            }
            catch (KordaOrmException) { }
        }
        try
        {
            Sql.SelectOne().Hint(profile, "3,");
            throw new InvalidOperationException("A query hint changed the degree of the declared projection.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-QUERY-002") { }
        var nativeHint = family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "SQL_BUFFER_RESULT" : "/* a display hint */";
        Emit("select-native-hint", Sql.Select(key).From(table).Hint(profile, nativeHint).OrderBy(key.Desc()).Option(profile, "LIMIT 1"));
        var moved = Sql.SelectOne().Hint(profile, nativeHint).Qualify(Sql.True());
        try
        {
            ExpansionLowering.BeforeDialect(moved.Node, profile, ExpansionCatalog.Describe(profile));
            throw new InvalidOperationException("A dialect rewrite moved fixed SQL into a different query block.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "select.fixed-text-through-derived") { }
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

        var rawCte = Sql.WithRecursive("prefix", "v").As(Sql.Select(Sql.Literal(10)));
        var prefix = rawCte.SelectOne().GetWith();
        var replay = Sql.SelectZero().WithClause(prefix);
        if (prefix is null || !prefix.GetRecursive() || replay.GetWith()!.GetCommonTableExpressions().Length != 1 ||
            replay.WithClause(null).GetWith() is not null || replay.Projection.Shape.Columns.Length != 1)
            throw new InvalidOperationException("Replacing the WITH prefix changed its scope or the query output.");

        var into = Sql.Select(Sql.Literal(41).As("quantity")).Into(Table.Define(Sql.Name("initial_name")));
        var replaced = into.WithIntoTable(Table.Define(Sql.Name("selected_quantity")));
        if (replaced.GetIntoTable().Node.Name.Last() != "selected_quantity" || into.GetIntoTable().Node.Name.Last() != "initial_name" ||
            ((IStatementPart)replaced).DeclaredResult is not null || !ReferenceEquals(into.Source, replaced.WithoutIntoTable()))
            throw new InvalidOperationException("The CTAS command changed its source or kept its row-returning execution protocol.");
        var ctas = new FixtureWriter(family);
        if (!DdlStatementRenderer.TryWrite(replaced.ToCommand().Node, ctas)) throw new InvalidOperationException("Expected CTAS.");
        File.WriteAllText(Path.Combine(directory, "select-into.ddl"), ctas.ToString());
        var nullValue = Sql.Literal((int?)null, SqlTypes.NullableInt32);
        var value = Sql.Literal((int?)7, SqlTypes.NullableInt32);
        var allNull = Sql.Select(nullValue.As("a"), nullValue.As("b"));
        var allValue = Sql.Select(value.As("a"), value.As("b"));
        var mixed = Sql.Select(nullValue.As("a"), value.As("b"));
        Emit("null-one-match", Sql.SelectOne().Where(allNull.UnionAll(mixed).IsNull()));
        Emit("null-two-matches", Sql.SelectOne().Where(allNull.UnionAll(allNull).IsNull()));
        Emit("notnull-one-match", Sql.SelectOne().Where(allValue.UnionAll(mixed).IsNotNull()));
        Emit("notnull-mixed", Sql.SelectOne().Where(mixed.IsNotNull()));
        Emit("null-empty-scalar", Sql.SelectOne().Where(Sql.Select(value).Where(Sql.False()).IsNull()));
        if (family == DatabaseFamily.Sqlite)
        {
            try
            {
                var writer = new FixtureWriter(family);
                writer.Visit(Sql.Select(key).From(table).IsNull().Node, 0);
                throw new InvalidOperationException("SQLite accepted an unbounded scalar query.");
            }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-006") { }
        }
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

        var reused = new Param<int>(dropped, "same", SqlTypes.Int32);
        var rebound = new Field<int>(SqlTypes.Int32, remove.Node, ParameterValues.Empty.With(reused, 17));
        var plainOnly=Sql.SelectOne().DistinctOn(remove).Distinct();
        if (!plainOnly.GetDistinct() || !plainOnly.GetDistinctOn().IsEmpty ||
            !ReferenceEquals(plainOnly.Captured.SelectCaptured([dropped]), ParameterValues.Empty))
            throw new InvalidOperationException("Whole-row DISTINCT retained a removed DISTINCT ON parameter.");
        var start=Sql.SelectQuery();
        if (start.Select(Sql.Project<int>(rebound)).Captured.GetCaptured(reused).Value != 17 ||
            start.AddSelect(rebound.As("chosen")).Projection.Shape.Columns.Single().Alias != "chosen" ||
            start.From(table, key).Projection.Shape.Columns.Length != 1)
            throw new InvalidOperationException("Deferred SELECT lost its output order, scope or captured input.");
        var replacementProjection = Sql.Select(remove).WithSelect(Sql.Project<int>(rebound));
        var replacementFilter = Sql.SelectOne().Where(remove.Eq(Sql.Literal(7))).WithWhere(rebound.Eq(Sql.Literal(17)));
        if (replacementProjection.Captured.GetCaptured(reused).Value != 17 || replacementFilter.Captured.GetCaptured(reused).Value != 17)
            throw new InvalidOperationException("A removed clause prevented reusing the same logical slot with its new value.");
        try
        {
            Sql.Select(remove).Where(remove.Eq(Sql.Literal(7))).WithSelect(Sql.Project<int>(rebound));
            throw new InvalidOperationException("A remaining clause accepted contradictory frozen values for the same slot.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-002") { }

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
