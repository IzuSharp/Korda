using Korda.Orm;

internal static partial class Program
{
    private static void IdentifiersAndTypes()
    {
        var quoted = Table.Define(Sql.Name("one.two", """a"b"""));
        var literal = Sql.Literal(new byte[] { 0, 39, 255 }, SqlTypes.Binary);
        var query = Sql.Select(literal.As("data")).From(quoted);
        Exact(SqlRenderer.Render(query, Pg).Sql, """SELECT decode('0027ff', 'hex') AS "data" FROM "one.two"."a""b" """.TrimEnd());
        Exact(SqlRenderer.Render(Sql.Select(Sql.Literal(@"it's\one", SqlTypes.Text).As("s")), Pg).Sql,
            """SELECT 'it''s\one' AS "s" """.TrimEnd());
        var instant = Sql.Literal(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(10), SqlTypes.TimestampTz);
        var instantSql = SqlRenderer.Render(Sql.Select(instant.As("t")), Pg);
        Check(instantSql.Sql.Contains("CAST('2025-01-01 00:00:00.000001+00:00' AS timestamp(6) with time zone)"));
        var unsignedYear = Sql.Extract(new DateOnly(2024, 2, 29), SqlDatePart.Year, SqlTypes.UInt64);
        var unsupportedResult = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(unsignedYear), Pg));
        Exact(unsupportedResult.Message, "Feature 'temporal.extract' is not supported by profile 'PostgreSql'.");
        Check(unsupportedResult.Operation == "Extract" && unsupportedResult.ExpressionPath == "Extract.ResultType" &&
            unsupportedResult.Profile == Pg);
        var localYear = Sql.Extract(instant, SqlDatePart.Year);
        var missingZone = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(localYear), Pg));
        Check(missingZone.ExpressionPath == "Extract.Operand" && missingZone.Profile == Pg);
        var utc = Pg with { Settings = Pg.Settings.Add("TimeZone", "UTC") };
        Check(SqlRenderer.Render(Sql.Select(localYear), utc).Sql.Contains("EXTRACT(YEAR FROM v)", StringComparison.Ordinal));
        var offset = Sql.Value(Sql.Param("clock", SqlTypes.OffsetTime));
        foreach (int precision in Enumerable.Range(0, 7))
        {
            var type = SqlTypes.Define<SqlOffsetTime>(SqlTypes.OffsetTime.Descriptor with
                { Facets = new(Precision: precision) }, SqlTypes.OffsetTime);
            var cast = SqlRenderer.Render(Sql.Select(offset.Cast(type).As("clock")), Pg);
            Exact(cast.Sql, $"SELECT CAST($1 AS time({precision}) with time zone) AS \"clock\"");
            Check(cast.Parameters is [{ Type.Facets.Precision: 6 }] && cast.Result.Columns.Single().Type == type.Descriptor);
        }
        var nanoseconds = SqlTypes.Define<SqlOffsetTime>(SqlTypes.OffsetTime.Descriptor with
            { Facets = new(Precision: 9) }, SqlTypes.OffsetTime);
        Reject("KORM-TYPE-006", () => SqlRenderer.Render(Sql.Select(offset.Cast(nanoseconds)), Pg));
        var impreciseColumn = Sql.Select(U.Column("at", nanoseconds)).From(U);
        var impreciseParameter = Sql.Select(Sql.Value(Sql.Param("clock", nanoseconds)));
        foreach (var (node, path) in new[] { (impreciseColumn.Node, "Column.Type"), (impreciseParameter.Node, "Parameter.Type") })
        {
            var error = Reject("KORM-DIALECT-001", () => Pg.Rules!.Lower(node, Pg));
            Check(error.Operation == "scalar.offsetTime" && error.Profile == Pg && error.ExpressionPath == path);
            Exact(error.Message, "Feature 'scalar.offsetTime' is not supported by profile 'PostgreSql'.");
        }
        Reject("KORM-DIALECT-001", () => SqlRenderer.Render(impreciseColumn, Pg));
        Reject("KORM-DIALECT-001", () => SqlRenderer.Render(impreciseParameter, Pg));
        var domain = DomainType<long>.Create(Sql.Name("sp.äce", """q"|:x"""), SqlTypes.Int64, _ => true);
        var f = U.Column("amount", domain.Type);
        Exact(SqlRenderer.Render(Sql.Select(f.Cast(domain.Type).As("n")).From(U), Pg).Sql,
            """SELECT CAST("u"."amount" AS "sp.äce"."q""|:x") AS "n" FROM "users" AS "u" """.TrimEnd());
        var array = AdvancedTypeCatalog.Array(SqlTypes.Int32);
        var numbers = U.Column("numbers", array.Type);
        Check(SqlRenderer.Render(Sql.Select(numbers.Cast(array.Type)).From(U), Pg).Sql.Contains(" AS integer[])"));
        Reject("KORM-TYPE-005", () => SqlRenderer.Render(Sql.Select(Sql.Literal("a\0b", SqlTypes.Text)), Pg));
    }

    private static void Upsert()
    {
        var id = Users.Column("id", SqlTypes.Int64);
        var name = Users.Column("name", SqlTypes.Text);
        var score = Users.Column("score", SqlTypes.NullableInt64);
        var email = Users.Column("email", SqlTypes.Text);
        var insert = Sql.InsertInto(Users, id, name, score, email).Values(Sql.Value(1L, SqlTypes.Int64),
            Sql.Value("Ada2", SqlTypes.Text), Sql.Value(99L, SqlTypes.NullableInt64), Sql.Value("a", SqlTypes.Text));
        var keyed = Sql.MergeInto(Users, id, name).Key(id).Values(1L, "Ada2");
        var delta = Sql.NewTable(insert, Sql.Project<long>(id.As("id")));
        var changedIds = Sql.Select(delta.Column("id", SqlTypes.Int64)).From(delta);
        string keyedSql = SqlRenderer.Render(keyed, Pg).Sql;
        string deltaSql = SqlRenderer.Render(changedIds, Pg).Sql;
        foreach (var upper in new[] { new Version(19, 0, 0), new Version(19, 0, 0, 0) })
        {
            var equivalent = Pg with { MaximumExclusive = upper };
            Exact(SqlRenderer.Render(keyed, equivalent).Sql, keyedSql);
            Exact(SqlRenderer.Render(changedIds, equivalent).Sql, deltaSql);
        }
        var outOfRange = Pg with { MaximumExclusive = new(19, 0, 0, 1) };
        Reject("KORM-DIALECT-003", () => SqlRenderer.Render(keyed, outOfRange));
        var update = Sql.Set(name, Sql.Excluded(name));
        var command = insert.OnConflict(id).DoUpdate(update).Returning(Sql.Project<Row<long,string>>(id.As("Id"), name.As("Name")));
        var result = SqlRenderer.RenderAndBind(command, Pg);
        Exact(result.Template.Sql, Fixture("pg-upsert"));
        Check(result.Template.Result.Columns is [{ Alias: "Id" }, { Alias: "Name" }]);
        var conflict = Reject("KORM-DIALECT-004", () => SqlRenderer.Render(insert.OnAnyUniqueKey().DoUpdate(update), Pg));
        Check(conflict.ExpressionPath == "Insert.Conflict.Target" && conflict.Profile?.Family == DatabaseFamily.PostgreSql);
        Exact(conflict.Message, "Conflict policy 'ConflictTarget' cannot preserve its declared target on 'PostgreSql'.");
        var targeted = insert.OnConflict(id).TargetWhere(id.Gt(0L)).DoUpdate(update).ConflictUpdateWhere(name.IsNotNull());
        var sql = SqlRenderer.Render(targeted, Pg).Sql;
        Check(sql.IndexOf(" WHERE ", StringComparison.Ordinal) < sql.IndexOf(" DO UPDATE", StringComparison.Ordinal) &&
            sql.LastIndexOf(" WHERE ", StringComparison.Ordinal) > sql.IndexOf(" DO UPDATE", StringComparison.Ordinal));
    }

    private static void SetAndCte()
    {
        var a = Sql.Select(Id.As("n")).From(U);
        var b = a.Where(Id.Ge(2L));
        var c = a.Where(Id.Eq(3L));
        var grouped = SqlRenderer.Render(a.Except(b.Except(c)), Pg);
        Check(grouped.Sql.Contains(" EXCEPT (SELECT ", StringComparison.Ordinal) && grouped.Sql.EndsWith(" = $2)", StringComparison.Ordinal));
        Check(grouped.Result.Columns is [{ Alias: "n" }]);
        var id = Users.Column("id", SqlTypes.Int64);
        var insert = Sql.InsertInto(Users, id).Values(Sql.Value(4L, SqlTypes.Int64)).Returning(Sql.Project<long>(id));
        var cte = Sql.Cte("changed", insert);
        var r = cte.As("c");
        var query = Sql.Select(r.Column("id", SqlTypes.Int64)).From(r).With(cte);
        var with = SqlRenderer.Render(query, Pg);
        var nested = query.AsTable("nested_change");
        var error = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(
            Sql.Select(nested.Column("id", SqlTypes.Int64)).From(nested), Pg));
        Check(error.Operation == "DmlCteTopLevel" && error.Profile?.Family == DatabaseFamily.PostgreSql);
        Check(error.ExpressionPath == "Cte.Body");
        Exact(error.Message, "Feature 'DmlCteTopLevel' is not supported by profile 'PostgreSql'.");
        var select = (SelectNode)query.Node;
        var recursive = select with { Ctes = [select.Ctes[0] with { Recursive = true }] };
        Reject("KORM-QUERY-002", () => SqlRenderer.Render(new Query<long>(query.Projection, recursive, query.Captured), Pg));
        Check(with.Sql.StartsWith("""WITH "changed"("id") AS (INSERT INTO "users" """, StringComparison.Ordinal) &&
            with.Sql.Contains("""FROM "changed" AS "c" """.TrimEnd(), StringComparison.Ordinal) && with.Parameters.Length == 1);
    }

    private static void DistinctAndQualify()
    {
        var other = U.Column("email", SqlTypes.Text);
        var distinct = Sql.Select(Id.As("Id")).From(U).DistinctOn(Id, Score);
        Check(SqlRenderer.Render(distinct.OrderBy(Score.Asc(), Id.Asc(), other.Asc()), Pg).Sql.Contains("DISTINCT ON"));
        Check(SqlRenderer.Render(distinct.OrderBy(Score.Asc()), Pg).Result.Columns.Length == 1);
        Check(SqlRenderer.Render(distinct.DistinctOn(Id, Id).OrderBy(Id.Asc(), other.Asc()), Pg).Sql.Contains("DISTINCT ON"));
        Reject("KORM-DIALECT-006", () => SqlRenderer.Render(distinct.OrderBy(Id.Asc(), other.Asc()), Pg));
        Reject("KORM-DIALECT-006", () => SqlRenderer.Render(distinct.OrderBy(Id.Asc(), other.Asc(), Score.Desc()), Pg));
        var rank = Sql.RowNumber().Over(Sql.Window().OrderBy(Id.Asc()));
        var qualifying = SqlRenderer.Render(Sql.Select(Id.As("Id")).From(U).Qualify(rank.Le(2L)), Pg);
        Check(qualifying.AppliedRuleIds.Contains("qualify.window-filter") && qualifying.Result.Columns is [{ Alias: "Id" }]);
    }

    private static void NestedAndAdvanced()
    {
        var nested = SqlRenderer.Render(Sql.Select(Nested.Optional(Sql.Project<long?>(Score), Id).As("user")).From(U), Pg);
        Check(nested.Result.Columns.Length == 2 && nested.Result.Columns[0].Type.Id.Value == "int64" &&
            nested.Result.Members.Single().Kind == ResultMemberKind.OptionalRow);
        var source = Sql.Select(Sql.Project<long>(Users.Column("id", SqlTypes.Int64))).From(Users)
            .OrderBy(Users.Column("id", SqlTypes.Int64).Asc());
        var children = SqlRenderer.Render(Sql.Select(Nested.Collect(source, new NestedOptions(4096, 16, 4)).As("items")), Pg);
        Check(children.Result.Columns is [{ ConversionId: "nested.payload.utf8", Type.Id.Value: "pg.jsonb" }] &&
            children.Sql.Contains("jsonb_agg(", StringComparison.OrdinalIgnoreCase));
        var range = AdvancedTypeCatalog.Int8Range;
        var field = U.Column("bounds", range.Type);
        var contains = Sql.RangeContains(range, field, Id);
        Check(SqlRenderer.Render(Sql.Select(Id).From(U).Where(contains), Pg).Sql.Contains(" @> "));
        Check(SqlRenderer.Render(Sql.Select(Sql.CurrentOffsetTime()), Pg).Sql.Contains("CURRENT_TIME", StringComparison.Ordinal));
        var column = SqlRenderer.Render(Sql.Select(U.Column("at", SqlTypes.OffsetTime)).From(U), Pg);
        Check(column.Result.Columns is [{ Type.Id.Value: "timetz" }]);
        var bound = SqlRenderer.Render(Sql.Select(Sql.Value(Sql.Param("at", SqlTypes.OffsetTime))), Pg);
        Check(bound.Parameters is [{ Type.Id.Value: "timetz" }]);
    }

    private static void WindowAndLock()
    {
        var nil = Sql.Select(Sql.Literal<long?>(null, SqlTypes.NullableInt64));
        var any = SqlRenderer.Render(Sql.Select(Sql.Field(Score.Gt(Sql.Any(nil))).As("hit")).From(U), Pg);
        Check(any.Result.Columns is [{ Type.Nullability: SqlNullability.Nullable }] &&
            any.Sql.Contains("ANY (SELECT CAST(NULL AS bigint)", StringComparison.Ordinal));
        Check(SqlRenderer.Render(Sql.Select(Sql.Literal(1L, SqlTypes.Int64)), Pg).Sql.Contains("CAST(1 AS bigint)"));
        var frame = Sql.Window().OrderBy(Id.Asc()).GroupsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow).Exclude(WindowExclusion.Ties);
        var query = Sql.Select(Sql.Count().FilterWhere(Score.IsNull()).Over("w").As("n")).From(U).Window(frame.As("w"));
        var text = SqlRenderer.Render(query, Pg).Sql;
        Check(text.Contains("FILTER (WHERE") && text.Contains("GROUPS BETWEEN 1 PRECEDING AND CURRENT ROW EXCLUDE TIES"));
        Check(SqlRenderer.Render(Sql.Select(Id).From(U).ForUpdate(U).NoWait(), Pg).Sql.EndsWith("""FOR UPDATE OF "u" NOWAIT"""));
    }

    private static void Ddl()
    {
        var name = Sql.Name("pg_sample");
        Reject("KORM-DIALECT-004", () => SqlRenderer.Render(Sql.AlterTable(name).DropPrimaryKey().ToCommand(), Pg));
        var ddl = SqlRenderer.Render(Sql.CreateTable(name).Column(Sql.Name("id"), SqlTypes.Int64).ToCommand(), Pg);
        Check(ddl.Sql.Contains("""CREATE TABLE "pg_sample" """) && ddl.Sql.Contains("\"id\" BIGINT"));
        Check(SqlRenderer.Render(Sql.DropTable(name).ToCommand(), Pg).Sql.StartsWith("""DROP TABLE "pg_sample" """.TrimEnd()));
    }
}

internal static partial class Program
{
    private static void PortableDescriptor()
    {
        var slot = Sql.Param("payload", SqlTypes.Binary);
        var query = Sql.Select(Sql.Value(slot).Cast(SqlTypes.Binary).As("bytes"));
        var select = (SelectNode)query.Node;
        var item = select.Projection.Single();
        var portable = SqlTypeDescriptor.FromMetadata(item.Type.Id, item.Type.ClrIdentity, item.Type.Nullability, item.Type.Facets);
        var cast = new CastNode(new ParameterNode(slot.Id, portable), portable, null);
        var reconstructed = new Query<byte[]>(query.Projection, select with {
            Projection = [item with { Expression = cast, Type = portable }]
        }, query.Captured);
        var compilerModel = SqlRenderer.Render(reconstructed, Pg);
        var runtime = SqlRenderer.Render(query, Pg);
        Check(compilerModel.Parameters is [{ Type.RuntimeClrType: null }] &&
            compilerModel.Sql == runtime.Sql && compilerModel.Result == runtime.Result &&
            compilerModel.Parameters.SequenceEqual(runtime.Parameters) && compilerModel.Id == runtime.Id);
        var restored = SqlTemplates.FromCompiled<byte[]>(compilerModel.Id, compilerModel.Sql, compilerModel.Profile,
            compilerModel.Parameters, compilerModel.ListParameters, compilerModel.Result, "0.4.0", compilerModel.AppliedRuleIds);
        Check(restored.Bind(ParameterValues.Empty.With(slot, [1, 2])).Template.Id == runtime.Id);
    }

    private static void TruthTable()
    {
        // jOOQ 3.21.10 And.accept, Or.accept and Not.accept, upstream commit
        // 3c58109e7ab69772de75e640852935ee7e284177, ORACLE-TRUTH-01 through 21.
        Condition[] inputs = [Sql.True(), Sql.False(), Sql.Unknown()];
        string[] negated = ["FALSE", "TRUE", "NULL"];
        string[,] conjunction = { { "TRUE", "FALSE", "NULL" }, { "FALSE", "FALSE", "FALSE" }, { "NULL", "FALSE", "NULL" } };
        string[,] disjunction = { { "TRUE", "TRUE", "TRUE" }, { "TRUE", "FALSE", "NULL" }, { "TRUE", "NULL", "NULL" } };
        for (int left = 0; left < inputs.Length; left++)
        {
            Assert(inputs[left].Not(), negated[left]);
            for (int right = 0; right < inputs.Length; right++)
            {
                Assert(inputs[left].And(inputs[right]), conjunction[left, right]);
                Assert(inputs[left].Or(inputs[right]), disjunction[left, right]);
            }
        }

        static void Assert(Condition expression, string sql)
        {
            var rendered = SqlRenderer.Render(Sql.Select(Sql.Field(expression).As("Value")), Pg);
            string token = sql == "NULL" ? "CAST(NULL AS boolean)" : sql;
            Exact(rendered.Sql, "SELECT " + token + " AS \"Value\"");
            Check(rendered.Result.Columns is [{ Alias: "Value", Type.Nullability: SqlNullability.Nullable }] &&
                rendered.Parameters.IsEmpty);
        }
    }
}
