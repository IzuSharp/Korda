using Korda.Orm;

internal static class FluentRenderCases
{
    private sealed record Reading(int Value);

    private sealed record DescriptorStatement(SqlNode StatementNode, ResultShape DeclaredResult) : IStatementPart
    {
        public ParameterValues StatementCaptures => ParameterValues.Empty;
    }

    private static void DescriptorProjection(SqlProfile profile)
    {
        var slot = Sql.Param("reading", SqlTypes.Int32);
        var query = Sql.Select(Sql.Project<Reading>(Sql.Value(slot).As("Value")));
        var runtime = SqlRenderer.Render(query, profile);
        var type = SqlTypes.Int32.Descriptor;
        var field = SqlSemanticBuilder.Parameter(slot.Id, type);
        var alias = SqlSemanticBuilder.Alias(field, "Value");
        var column = SqlSemanticBuilder.ProjectColumn(alias, type, 0, ordinalAliases: false);
        var node = SqlSemanticBuilder.SelectProjection([new(field, column.Alias, type)]);
        var statement = new DescriptorStatement(node, ResultShape.Flat([column]));
        var compiled = SqlRenderer.Compile(statement, profile, null);
        Require(compiled.Id == runtime.Id && compiled.Sql == runtime.Sql &&
            compiled.Parameters is [{ Ordinal: 0, Slot: var id }] && id == slot.Id &&
            compiled.Parameters.SequenceEqual(runtime.Parameters) && compiled.Lists.SequenceEqual(runtime.ListParameters) &&
            compiled.Result is { } result && result.Columns.SequenceEqual(runtime.Result.Columns) &&
            result.Members.SequenceEqual(runtime.Result.Members) && compiled.AppliedRules.SequenceEqual(runtime.AppliedRuleIds),
            "Descriptor projection differs from runtime DTO rendering");
    }

    private static void JsonPathFallbackScopes()
    {
        var parent = Table.Define(Sql.Name("parent")).As("j");
        var child = Table.Define(Sql.Name("child")).As("k");
        var parentId = parent.Column("id", SqlTypes.Int32);
        var childId = child.Column("id", SqlTypes.Int32);
        var parentValue = parent.Column("v", SqlTypes.NullableText);
        var childValue = child.Column("v", SqlTypes.NullableText);
        var scalar = Sql.JsonValue(Sql.Value((JsonText?)JsonText.Parse("{}")), Sql.Literal("$.items"))
            .Returning(SqlTypes.NullableText);
        var condition = Sql.Case(SqlTypes.NullableText)
            .When(parentId.Eq(Sql.One()), parentValue).Else(Sql.Literal("other", SqlTypes.NullableText));
        var documentType = Sql.GetDataType<JsonText?>();
        var first = Sql.Param("first", documentType);
        var second = Sql.Param("second", documentType);
        var input = Sql.Param("document", documentType);
        var documentCondition = Sql.Case(documentType).When(parentId.Eq(Sql.One()), Sql.Value(first)).Else(Sql.Value(second));
        var wrapped = Sql.JsonQuery(Sql.Value(input), Sql.Literal("$.items[*]"))
            .Returning(documentType).WithUnconditionalWrapper().DefaultOnEmpty(documentCondition);
        var subquery = Sql.Select(childValue).From(child).Where(childId.Eq(parentId));
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var profile = RenderProfiles.For(family);
            var document = SqlRenderer.Render(Sql.Select(wrapped).From(parent), profile);
            Require(document.Parameters.Length == 3 &&
                document.Parameters.Select(p => p.Slot).ToHashSet().SetEquals([first.Id, second.Id, input.Id]), document.Sql);
            var firstName = document.Parameters.Single(p => p.Slot == first.Id).Name;
            var secondName = document.Parameters.Single(p => p.Slot == second.Id).Name;
            Require(document.Sql.Contains($"CASE WHEN `j`.`id` = 1 THEN @{firstName} ELSE @{secondName} END") &&
                document.Sql.Contains("FROM `parent` AS `j`"), document.Sql);
            var chosen = SqlRenderer.Render(Sql.Select(scalar.DefaultOnEmpty(condition)).From(parent), profile).Sql;
            Require(chosen.Contains("`j`.`id`") && chosen.Contains("`j`.`v`") &&
                chosen.Contains(" AS q0j"), chosen);
            var selected = SqlRenderer.Render(Sql.Select(scalar.DefaultOnEmpty(Sql.ScalarReference(subquery.LimitLiteral(1))))
                .From(parent), profile).Sql;
            Require(selected.Contains("`k`.`v`") && selected.Contains("`k`.`id`") &&
                selected.Contains("`j`.`id`") && selected.Contains(" AS q0j"), selected);
            try
            {
                SqlRenderer.Render(Sql.Select(scalar.DefaultOnEmpty(Sql.ScalarReference(subquery))).From(parent), profile);
                throw new Exception("An unbounded default subquery reached the SQL writer.");
            }
            catch (KordaOrmException error) when (error is { Code: "KORM-DIALECT-001",
                Operation: "document.json-table-path.default-scope" }) { }
        }
    }

    internal static void Run()
    {
        var sqliteReal = RenderProfiles.For(DatabaseFamily.Sqlite);
        foreach (var (value, token) in new[] { (-8.0, "-8.0"), (-0.0, "-0.0"), (1.25, "1.25"), (1e20, "1E+20") })
        {
            var real = SqlRenderer.Render(Sql.Select(Sql.Literal(value).As("n")), sqliteReal);
            Require(real.Sql == $"SELECT {token} AS \"n\"", real.Sql);
        }
        var real32 = SqlRenderer.Render(Sql.Select(Sql.Literal(8f).As("n")), sqliteReal);
        Require(real32.Sql == "SELECT 8.0 AS \"n\"", real32.Sql);
        MySqlOrderAndCast();
        JsonPathFallbackScopes();
        var tiles = Sql.Select(Sql.Ntile(Sql.Two()).Over(Sql.Window()).As("bucket"));
        var pgTiles = SqlRenderer.Render(tiles, RenderProfiles.For(DatabaseFamily.PostgreSql));
        Require(pgTiles.Sql == "SELECT CAST(ntile(2) OVER () AS bigint) AS \"bucket\"", pgTiles.Sql);
        var sqliteTiles = SqlRenderer.Render(tiles, sqliteReal);
        Require(sqliteTiles.Sql == "SELECT ntile(2) OVER () AS \"bucket\"", sqliteTiles.Sql);
        var rules = new RenderProfiles.Rules();
        var pg = RenderProfiles.For(DatabaseFamily.PostgreSql, rules);
        var users = Table.Define(new(["users"])).As("u");
        var id = users.Column("id", SqlTypes.Int32);
        var slot = Sql.Param("id", SqlTypes.Int32);
        var query = Sql.Select(id.As("Id")).From(users).Where(id.Eq(slot)).OrderBy(id.Asc());
        var plan = SqlRenderer.Render(query, pg);
        Require(plan.Sql == """SELECT "u"."id" AS "Id" FROM "users" AS "u" WHERE "u"."id" = $1 ORDER BY "u"."id" ASC""", plan.Sql);
        Require(plan.Parameters is [{ Slot: var actual, Ordinal: 0, Name.Length: 0 }] && actual == slot.Id, "PostgreSQL layout");
        Require(plan.Result.Columns is [{ Alias: "Id" }] && plan.Profile.Rules is null, "Frozen result and profile");
        Require(rules.Descriptions == 1 && rules.Lowerings == 1, "One capability snapshot and one dialect lowering");

        var repeated = query.Where(id.Eq(slot).Or(id.Gt(slot)));
        var numbered = SqlRenderer.Render(repeated, pg);
        Require(numbered.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]) &&
            numbered.Sql.Contains("$1", StringComparison.Ordinal) && numbered.Sql.Contains("$2", StringComparison.Ordinal), "Repeated slot");
        var sqlite = SqlRenderer.Render(repeated, RenderProfiles.For(DatabaseFamily.Sqlite));
        Require(sqlite.Parameters.Select(p => p.Name).SequenceEqual(["p0", "p1"]) && sqlite.Sql.Contains("@p1", StringComparison.Ordinal), "Named physical order");
        var bound = SqlRenderer.RenderAndBind(repeated, pg, ParameterValues.Empty.With(slot, 4));
        var rebound = SqlRenderer.RenderAndBind(repeated, pg, ParameterValues.Empty.With(slot, 9));
        Require(bound.Template.Id == rebound.Template.Id && bound.Values.GetCaptured(slot).Value == 4 &&
            rebound.Values.GetCaptured(slot).Value == 9, "No value retention across bindings");

        var list = Sql.ListParam("ids", SqlTypes.Int32);
        var membership = query.Where(id.In(list));
        var zero = SqlRenderer.Render(membership, pg, RenderShape.Empty.WithList(list, 0));
        Require(zero.ListParameters is [{ Count: 0 }] && zero.Parameters.IsEmpty && zero.Sql.Contains("WHERE FALSE", StringComparison.Ordinal), "Empty membership");
        Fails("KORM-BIND-001", () => zero.Bind(ParameterValues.Empty));
        var three = SqlRenderer.RenderAndBind(membership, pg, ParameterValues.Empty.WithList(list, new[] { 2, 3, 5 }));
        Require(three.Template.Parameters.Select(p => p.ElementIndex).SequenceEqual([0, 1, 2]), "Expanded physical indices");
        Fails("KORM-BIND-003", () => three.Template.Bind(ParameterValues.Empty.WithList(list, new[] { 2, 5 })));

        var distinct = Sql.Select(id).From(users).DistinctOn(id).OrderBy(id.Asc());
        var nativeDistinct = SqlRenderer.Render(distinct, pg);
        var emulatedDistinct = SqlRenderer.Render(distinct, RenderProfiles.For(DatabaseFamily.Sqlite));
        Require(nativeDistinct.AppliedRuleIds.IsEmpty && nativeDistinct.Sql.Contains("DISTINCT ON", StringComparison.Ordinal),
            "Native DISTINCT ON");
        Require(emulatedDistinct.AppliedRuleIds.SequenceEqual(["distinct-on.row-number"]) &&
            emulatedDistinct.Sql.Contains("ROW_NUMBER()", StringComparison.OrdinalIgnoreCase),
            $"Ranked DISTINCT ON ({string.Join(", ", emulatedDistinct.AppliedRuleIds)}): {emulatedDistinct.Sql}");
        var compiledDistinct = SqlTemplates.FromCompiled<int>(emulatedDistinct.Id, emulatedDistinct.Sql,
            emulatedDistinct.Profile, emulatedDistinct.Parameters, emulatedDistinct.ListParameters,
            emulatedDistinct.Result, "0.4.0", emulatedDistinct.AppliedRuleIds);
        Require(compiledDistinct.AppliedRuleIds.SequenceEqual(emulatedDistinct.AppliedRuleIds), "Compiled expansion trace");

        var output = Enumerable.Range(0, 12).AsParallel().Select(_ => SqlRenderer.Render(query, pg)).ToArray();
        Require(output.All(t => t.Sql == plan.Sql && t.Id == plan.Id && t.Parameters.AsSpan().SequenceEqual(plan.Parameters.AsSpan())), "Concurrent deterministic rendering");
        var independent = Table.Define(new(["users"])).As("u");
        var secondId = independent.Column("id", SqlTypes.Int32);
        var secondSlot = Sql.Param("some-other-label", SqlTypes.Int32);
        var other = SqlRenderer.Render(Sql.Select(secondId.As("Id")).From(independent)
            .Where(secondId.Eq(secondSlot)).OrderBy(secondId.Asc()), pg);
        Require(other.Id == plan.Id, "Equivalent independently allocated relations and slots");
        Fails("KORM-BIND-001", () => other.Bind(ParameterValues.Empty.With(slot, 1)));
        Require(SqlRenderer.Render(Sql.Select(Sql.Literal(1, SqlTypes.Int32)), pg).Id !=
                SqlRenderer.Render(Sql.Select(Sql.Literal(2, SqlTypes.Int32)), pg).Id, "Literal bytes");
        var escaped = SqlRenderer.Render(Sql.Select(id.As("x\"y")).From(users), pg);
        Require(escaped.Sql.Contains("\"x\"\"y\"", StringComparison.Ordinal), "Identifier quoting");
        ProfileFactories();
        Fails("KORM-SCOPE-001", () => SqlRenderer.Render(Sql.Select(id), pg));

        var innerTable = users.Where(id.Gt(slot));
        var filtered = SqlRenderer.Render(Sql.Select(innerTable.Column("id", SqlTypes.Int32)).From(innerTable), pg);
        Require(filtered.Sql.Contains("SELECT * FROM", StringComparison.Ordinal) &&
            filtered.Parameters is [{ Slot: var filterSlot }] && filterSlot == slot.Id, "Table-local predicate scope");
        var upper = users.As("U");
        var twoNames = Sql.Select(id).From(users).Join(upper, upper.Column("id", SqlTypes.Int32).Eq(id));
        Fails("KORM-SCOPE-002", () => SqlRenderer.Render(twoNames, RenderProfiles.For(DatabaseFamily.Sqlite)));
        Require(SqlRenderer.Render(twoNames, pg).Sql.Contains("\"U\"", StringComparison.Ordinal), "PostgreSQL quoted alias case");
        var aliases = Sql.Select(id.As("ID"), id.As("id")).From(users);
        Fails("KORM-SCOPE-002", () => SqlRenderer.Render(aliases, RenderProfiles.For(DatabaseFamily.Sqlite)));
        var unicodeAliases = Sql.Select(id.As("Å"), id.As("å")).From(users);
        Require(SqlRenderer.Render(unicodeAliases, RenderProfiles.For(DatabaseFamily.Sqlite)).Result.Columns.Length == 2,
            "SQLite folds only ASCII identifiers");

        var registeredRules = ExpansionCatalog.ForProfile(pg).Where(entry => entry.Phase == ExpansionPhase.Dialect &&
            entry.State == SqlCapabilityState.Emulated).Select(entry => entry.LoweringRuleId!).Distinct().Take(2).ToArray();
        Require(registeredRules.Length == 2, "Expected registered dialect rules");
        var commandTable = Table.Define(new(["ledger"]));
        var amount = commandTable.Column("amount", SqlTypes.Int32);
        var insert = Sql.InsertInto(commandTable, amount).Values(Sql.Value(slot));
        var mutation = SqlRenderer.RenderAndBind(insert, pg, ParameterValues.Empty.With(slot, 11));
        Require(mutation.Template.Sql == """INSERT INTO "ledger" ("amount") VALUES ($1)""" &&
            mutation.Template.Parameters is [{ Slot: var amountSlot }] && amountSlot == slot.Id, "INSERT parameter");
        Fails("KORM-QUERY-003", () => SqlRenderer.Render(Sql.DeleteFrom(commandTable), pg));
        var savepoint = SqlRenderer.Render(Sql.Savepoint("anchor"), pg);
        Require(savepoint.Sql == "SAVEPOINT \"anchor\"" &&
            savepoint.SessionRequirement == StatementSessionRequirement.CallerSavepoints, "Savepoint admission");
        Require(SqlRenderer.RenderAndBind(Sql.Commit(), pg).Template.SessionRequirement ==
            StatementSessionRequirement.DriverOnly, "Driver-only SQL export");
        Require(SqlRenderer.Render(Sql.SetLocal(new SqlName(["application_name"]), Sql.Literal("worker", SqlTypes.Text)),
            pg).SessionRequirement == StatementSessionRequirement.CallerTransaction, "Caller transaction admission");
        var declared = Sql.Command(pg, "UPDATE ledger SET amount={0}+{0} WHERE amount>0", SqlTemplatePart.From(Sql.Value(slot)));
        var declaredUpdate = SqlRenderer.Render(declared, pg);
        Require(declaredUpdate.Sql == "UPDATE ledger SET amount=$1+$2 WHERE amount>0" &&
            declaredUpdate.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]), "Declared UPDATE hole order");
        Require(declaredUpdate.RequiresZeroRowsets && declaredUpdate.Bind(ParameterValues.Empty.With(slot, 3)).Template.RequiresZeroRowsets &&
            !mutation.Template.RequiresZeroRowsets && !savepoint.RequiresZeroRowsets, "Declared DML result protocol");
        var restoredUpdate = SqlTemplates.FromCompiledCommand(declaredUpdate.Id, declaredUpdate.Sql,
            declaredUpdate.Profile, declaredUpdate.Parameters, declaredUpdate.ListParameters, "0.4.0",
            declaredUpdate.SessionRequirement, declaredUpdate.AppliedRuleIds, declaredUpdate.RequiresZeroRowsets);
        Require(restoredUpdate.RequiresZeroRowsets, "Restored declared command observes result sets");
        Fails("KORM-BIND-002", () => SqlTemplates.FromCompiledCommand(declaredUpdate.Id, declaredUpdate.Sql,
            declaredUpdate.Profile, declaredUpdate.Parameters, declaredUpdate.ListParameters, "0.4.0",
            StatementSessionRequirement.CallerSavepoints, declaredUpdate.AppliedRuleIds, true));
        var tid = SqlRenderer.Render(Sql.Select(Sql.Literal(new SqlTupleId(65537, 258), SqlTypes.TupleId)), pg);
        Require(tid.Sql.Contains("CAST('(65537,258)' AS pg_catalog.tid)", StringComparison.Ordinal), "Typed tuple-id literal");
        var tooMany = RenderShape.Empty.WithList(list, 65536);
        Fails("KORM-DIALECT-002", () => SqlRenderer.Render(membership, pg, tooMany));

        // One scalar occurrence and two lists of Int32.MaxValue exceed even Int32.
        var huge = query.Where(id.In(list).Or(id.Eq(slot)).Or(id.In(list)));
        try
        {
            _ = SqlRenderer.Render(huge, pg, RenderShape.Empty.WithList(list, int.MaxValue));
            throw new InvalidOperationException("Oversized final layout produced a template.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-002" &&
            e.Message == "Parameter count 4294967295 exceeds profile limit 65535.") { }

        var maria = RenderProfiles.For(DatabaseFamily.MariaDb);
        Require(DecimalSpelling(maria, 65, 38, SqlTypeSpelling.Cast) == "DECIMAL(65,38)", "MariaDB decimal upper boundary");
        Fails("KORM-DIALECT-001", () => DecimalSpelling(maria, 65, 39, SqlTypeSpelling.Cast));
        Fails("KORM-DIALECT-001", () => DecimalSpelling(maria, 66, 1, SqlTypeSpelling.Declaration));
        Fails("KORM-DIALECT-001", () => DecimalSpelling(RenderProfiles.For(DatabaseFamily.MySql), 65, 31, SqlTypeSpelling.Cast));
        Require(SqlTypes.Uuid.GetCastTypeName(maria) == "UUID" && SqlTypes.Time.GetCastTypeName(maria) == "TIME(6)" &&
            SqlTypes.Timestamp.GetCastTypeName(maria) == "DATETIME(6)", "MariaDB UUID and temporal cast targets");

        var duplicate = new RenderProfiles.Rules { AppliedRules = registeredRules, Rewrite = node => node is SelectNode { Where: { } where } select
            ? select with { Where = new JunctionNode(BooleanKind.Or, where, where) } : node };
        DescriptorProjection(RenderProfiles.For(DatabaseFamily.PostgreSql, duplicate));
        var doubled = SqlRenderer.Render(query, RenderProfiles.For(DatabaseFamily.PostgreSql, duplicate));
        Require(doubled.Parameters.Select(p => p.Slot).SequenceEqual([slot.Id, slot.Id]), "Dialect-introduced occurrence");
        Require(doubled.AppliedRuleIds.SequenceEqual(registeredRules), "Applied rules retain dialect callback order");
        var restored = SqlTemplates.FromCompiled<int>(doubled.Id, doubled.Sql, doubled.Profile, doubled.Parameters,
            doubled.ListParameters, doubled.Result, "0.4.0", doubled.AppliedRuleIds);
        Require(restored.AppliedRuleIds.SequenceEqual(registeredRules), "Compiled rule restoration");
        duplicate.AppliedRules = [registeredRules[1], registeredRules[0]];
        Require(SqlRenderer.Render(query, RenderProfiles.For(DatabaseFamily.PostgreSql, duplicate)).Id != doubled.Id,
            "Rule order contributes to the fluent fingerprint");
        duplicate.AppliedRules = ["unknown.rule"];
        Fails("KORM-DIALECT-001", () => SqlRenderer.Render(query, RenderProfiles.For(DatabaseFamily.PostgreSql, duplicate)));
        duplicate.AppliedRules = [""];
        Fails("KORM-DIALECT-001", () => SqlRenderer.Render(query, RenderProfiles.For(DatabaseFamily.PostgreSql, duplicate)));
        Console.WriteLine("Native Fluent rendering, scopes, dialect callback order and shape identities passed.");
    }

    private static void MySqlOrderAndCast()
    {
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var profile = RenderProfiles.For(family);
            foreach (var (value, token) in new[] { (1.0000000000000002, "1.0000000000000002E0"), (1d, "1E0"), (-0d, "-0E0"), (1e20, "1E+20") })
            {
                var rendered = SqlRenderer.Render(Sql.Select(Sql.Literal(value).As("n")), profile);
                Require(rendered.Sql == $"SELECT {token} AS `n`", rendered.Sql);
            }
            var param = Sql.Param("n", SqlTypes.NullableInt32);
            var n = Sql.Value(param);
            var order = SqlRenderer.Render(Sql.Select(n.As("n")).OrderBy(n.Desc().NullsFirst()), profile);
            Require(order.Sql == "SELECT @p0 AS `n` ORDER BY (@p1 IS NOT NULL) ASC, CASE WHEN TRUE THEN @p2 END DESC", order.Sql);
            Require(order.Parameters.Select(p => (p.Slot, p.Ordinal, p.Name)).SequenceEqual(
                [(param.Id, 0, "p0"), (param.Id, 1, "p1"), (param.Id, 2, "p2")]), "Named projection and sort occurrences");
            var specification = Sql.Window().PartitionBy(Sql.Two()).OrderBy(n.Asc());
            var window = SqlRenderer.Render(Sql.Select(Sql.RowNumber().Over(specification)).OrderBy(1), profile);
            Require(window.Sql.Contains("PARTITION BY CASE WHEN TRUE THEN 2 END ORDER BY CASE WHEN TRUE THEN @p0 END ASC",
                StringComparison.Ordinal) && window.Sql.EndsWith("ORDER BY 1", StringComparison.Ordinal) &&
                window.Parameters is [{ Ordinal: 0, Slot: var sorted }] && sorted == param.Id, window.Sql);
            var random = Sql.Rand().As("r");
            var randomOrder = SqlRenderer.Render(Sql.Select(random).OrderBy(random.Asc().NullsLast()), profile);
            Require(randomOrder.Sql.EndsWith("ORDER BY 1 ASC", StringComparison.Ordinal) &&
                randomOrder.Sql.Split("RAND()", StringSplitOptions.None).Length == 2, randomOrder.Sql);
            var nullableRandom = Sql.Rand().NullIf(Sql.Literal(0.5d)).As("r");
            Fails("KORM-DIALECT-006", () => SqlRenderer.Render(
                Sql.Select(nullableRandom).OrderBy(nullableRandom.Asc().NullsLast()), profile));
        }
        var mysql = RenderProfiles.For(DatabaseFamily.MySql);
        var cast = SqlRenderer.Render(Sql.Select(Sql.Literal("42").Cast(SqlTypes.Text).As("s")), mysql);
        Require(cast.Sql == "SELECT CAST('42' AS " + SqlTypes.Text.GetCastTypeName(mysql) + ") AS `s`" &&
            cast.Sql.Contains("CHAR CHARACTER SET utf8mb4", StringComparison.Ordinal), cast.Sql);
        Require(SqlTypes.Time.GetCastTypeName(mysql) == "TIME(6)" &&
            SqlTypes.Timestamp.GetCastTypeName(mysql) == "DATETIME(6)", "MySQL temporal cast names");
        Require(SqlTypeSpellings.Cast(SqlTypes.Decimal.Descriptor with { Facets = new(Precision: 66) }, mysql.Family) is null,
            "MySQL decimal precision limit");
    }

    private static void ProfileFactories()
    {
        var simple = Sql.Select(Sql.Literal(1).As("value"));
        var outOfScope = Table.Define(Sql.Name("absent")).Column("value", SqlTypes.Int32);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var registered = RenderProfiles.For(family);
            var profile = new SqlProfile(family, registered.MinimumVersion, registered.MaximumExclusive,
                registered.Placeholders, registered.Settings);
            var foreign = RenderProfiles.For(family == DatabaseFamily.Sqlite ? DatabaseFamily.PostgreSql : DatabaseFamily.Sqlite);
            var foreignField = Sql.Fragment(foreign, "{0}", SqlTemplatePart.From(Sql.Literal(1))).AsField(SqlTypes.Int32);
            foreach (var query in new[] { simple, Sql.Select(foreignField) })
            {
                var error = Fails("KORM-DIALECT-001", () => SqlRenderer.Render(query, profile));
                Require(error.Operation == "render.requires-profile-factory" && error.Profile == profile &&
                    error.ExpressionPath == "Profile.Rules" &&
                    error.Message == $"Feature 'Fluent Render without {family}Profile.Create' is not supported by profile '{family}'.",
                    error.Message);
            }
            Fails("KORM-SCOPE-001", () => SqlRenderer.Render(Sql.Select(outOfScope), profile));
            var declared = SqlTemplates.Declare<int>("SELECT 1", profile, [], simple.Projection.Shape);
            Require(declared.Sql == "SELECT 1", "Declared SQL accepts a metadata-only profile");
        }
    }

    private static string DecimalSpelling(SqlProfile profile, int precision, int scale, SqlTypeSpelling spelling)
    {
        var runtime = SqlTypes.Decimal.Descriptor;
        var metadata = SqlTypeDescriptor.FromMetadata(runtime.Id, runtime.ClrIdentity, runtime.Nullability,
            new(Precision: precision, Scale: scale));
        return SqlTypeSpellings.Get(metadata, profile, spelling);
    }

    private static KordaOrmException Fails(string diagnostic, Action action)
    {
        try { action(); }
        catch (KordaOrmException exception) when (exception.Code == diagnostic) { return exception; }
        throw new InvalidOperationException("Expected " + diagnostic);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
