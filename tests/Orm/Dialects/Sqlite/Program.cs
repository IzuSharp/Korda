using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var profile = SqliteProfile.Create();
foreach (var minimum in new[] { new Version(3, 45, 3), new Version(3, 46), new Version(3, 53, 4) })
{
    var narrowed = profile with { MinimumVersion = minimum };
    var elapsed = SqlRenderer.Render(Sql.Select(Sql.Literal(TimeSpan.FromTicks(-123450)).As("v")), narrowed);
    var absent = SqlRenderer.Render(Sql.Select(Sql.Literal((TimeSpan?)null).As("v")), narrowed);
    Check(elapsed.Sql == "SELECT -12345 AS \"v\"" &&
        elapsed.Result.Columns is [{ Type.Id.Value: "interval-day-second" }] && elapsed.Parameters.IsEmpty, elapsed.Sql);
    Check(absent.Sql == "SELECT CAST(NULL AS INTEGER) AS \"v\"" &&
        absent.Result.Columns is [{ Type.Nullability: SqlNullability.Nullable }], absent.Sql);
}
var squareRoot = Sql.Select(Sql.Sqrt(Sql.Literal(9d)));
var withMath = profile with { Settings = profile.Settings.SetItem("sqlite.enable_math_functions", "1") };
var rootSql = SqlRenderer.Render(squareRoot, withMath).Sql;
foreach (var upper in new[] { new Version(4, 0, 0), new Version(4, 0, 0, 0) })
    Check(SqlRenderer.Render(squareRoot, withMath with { MaximumExclusive = upper }).Sql == rootSql, "equal SQLite upper bounds");
foreach (var noMath in new[] { profile, profile with { Settings = profile.Settings.SetItem("sqlite.enable_math_functions", "0") } })
{
    var error = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(squareRoot, noMath));
    Check(error.Profile == noMath && error.Operation == "sqlite.compile-option.enable-math-functions" &&
        error.ExpressionPath == "Profile.Settings.sqlite.enable_math_functions", error.Message);
}
var outsideMath = Reject("KORM-DIALECT-003", () =>
    SqlRenderer.Render(squareRoot, withMath with { MaximumExclusive = new Version(4, 0, 0, 1) }));
Check(outsideMath.ExpressionPath == "Profile.MaximumExclusive", outsideMath.Message);

var users = Table.Define(new(["users"])).As("u");
var id = users.Column("id", SqlTypes.Int64);
var name = users.Column("name", SqlTypes.Text);
var score = users.Column("score", SqlTypes.Int64);
var seq = users.Column("seq", SqlTypes.Int64);
var two = Sql.Param("threshold", SqlTypes.Int64);
var rows = Sql.Select(id.As("Id")).From(users);
var repeat = rows.Where(score.Ge(two).Or(id.Eq(two))).OrderBy(id.Asc());
var repeated = SqlRenderer.Render(repeat, profile);
Check(repeated.Sql == """SELECT "u"."id" AS "Id" FROM "users" AS "u" WHERE ("u"."score" >= @p0 OR "u"."id" = @p1) ORDER BY "u"."id" ASC""", repeated.Sql);
Check(repeated.Parameters.Select(p => (p.Slot, p.ElementIndex, p.Ordinal, p.Name, p.Type.Id.Value))
    .SequenceEqual([(two.Id, -1, 0, "p0", "int64"), (two.Id, -1, 1, "p1", "int64")]) &&
    repeated.Result.Columns is [{ Alias: "Id", Ordinal: 0, Type.Id.Value: "int64" }], "repeated slot and result shape");
var offset = SqlRenderer.Render(rows.Offset(1), profile);
Check(offset.Sql.EndsWith("LIMIT -1 OFFSET @p0", StringComparison.Ordinal) &&
    offset.Parameters is [{ Name: "p0", Type.Id.Value: "int32" }], offset.Sql);

Check(profile.MinimumVersion == new Version(3,45) && profile.MaximumExclusive == new Version(4,0) &&
    profile.Settings["max_parameters"] == "32766" && SqliteProfile.Create(50000) == profile &&
    profile.Placeholders == PlaceholderStyle.Named, "profile interval and maximum");
void RejectSetting(SqlProfile invalid, string name, string required, string? path = null)
{
    var error = Reject("KORM-DIALECT-003", () => SqlRenderer.Render(rows, invalid));
    Check(error.Profile == invalid && error.Operation == name && error.ExpressionPath == (path ?? "Profile.Settings." + name) &&
        error.Message == $"Profile setting '{name}' must be '{required}'.", error.Message);
}
RejectSetting(profile with { MinimumVersion = new(3,44,9) }, "version", "[3.45,4.0)", "Profile.MinimumVersion");
RejectSetting(profile with { MaximumExclusive = new(4,0,1) }, "version", "[3.45,4.0)", "Profile.MaximumExclusive");
RejectSetting(profile with { MinimumVersion = new(3,45,0), MaximumExclusive = new(3,45) }, "version", "[3.45,4.0)", "Profile.MaximumExclusive");
RejectSetting(profile with { Placeholders = PlaceholderStyle.Numbered }, "placeholders", "Named", "Profile.Placeholders");
RejectSetting(profile with { Family = DatabaseFamily.MySql }, "family", "Sqlite", "Profile.Family");
foreach (var key in new[] { "double_quoted_string_literals", "json", "returning", "rules_version" })
    RejectSetting(profile with { Settings = profile.Settings.Remove(key) }, key, profile.Settings[key]);
RejectSetting(profile with { Settings = profile.Settings.SetItem("max_parameters", "32767") }, "max_parameters", "1..32766");
var invalidLimit = Reject("KORM-DIALECT-003", () => SqliteProfile.Create(0));
Check(invalidLimit.Operation == "max_parameters" && invalidLimit.Message == "Profile setting 'max_parameters' must be 'positive'.", invalidLimit.Message);
void RejectFeature(string feature, string path, Action render)
{
    var error = Reject("KORM-DIALECT-001", render);
    Check(error.Profile == profile && error.ExpressionPath == path &&
        error.Message == $"Feature '{feature}' is not supported by profile 'Sqlite'.", error.Message);
}
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(rows, repeated.Profile));
try { SqlRenderer.Render(Sql.Select(Sql.CastNull<DateOnly>()), profile); throw new Exception("Missing SQLite CAST target."); }
catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" && error.Operation == "sqlite.cast") { }
RejectFeature("timetz", "Column.Type", () => SqlRenderer.Render(Sql.Select(users.Column("clock", SqlTypes.OffsetTime)).From(users), profile));
RejectFeature("timetz", "Parameter.Type", () => SqlRenderer.Render(Sql.Select(Sql.Value(Sql.Param("clock", SqlTypes.NullableOffsetTime))), profile));

var small = SqliteProfile.Create(2);
Check(SqlRenderer.Render(repeat, small).Parameters.Length == 2, "reduced limit");
var list = Sql.ListParam("keys", SqlTypes.Int64);
var membership = rows.Where(id.In(list));
var overflow = Reject("KORM-DIALECT-002", () => SqlRenderer.Render(membership, small, RenderShape.Empty.WithList(list, 3)));
Check(overflow.ExpressionPath == "Parameters[2]" && overflow.Message == "Parameter count 3 exceeds profile limit 2.", overflow.Message);
var maximum = SqlRenderer.Render(membership, profile, RenderShape.Empty.WithList(list, 32766));
Check(maximum.Parameters.Length == 32766 && maximum.Parameters[^1] is { Ordinal: 32765, Name: "p32765" }, "physical budget boundary");
Reject("KORM-DIALECT-002", () => SqlRenderer.Render(membership, profile, RenderShape.Empty.WithList(list, 32767)));
var empty = SqlRenderer.Render(membership, small, RenderShape.Empty.WithList(list, 0));
Check(empty.Parameters.IsEmpty && empty.Sql.EndsWith("WHERE FALSE", StringComparison.Ordinal), empty.Sql);

var entries = Sql.JsonEach(name).As("entry");
var correlatedJson = Sql.Select(entries.Column("type", SqlTypes.Text)).From(users).CrossJoin(entries);
var jsonSql = SqlRenderer.Render(correlatedJson, profile).Sql;
Check(jsonSql.Contains("json_each(", StringComparison.Ordinal) && !jsonSql.Contains("LATERAL", StringComparison.Ordinal), jsonSql);

var marker = Sql.Value(two).As("marker");
var localAlias = Sql.Select(marker).From(users).OrderBy(marker.Desc()).LimitLiteral(1);
var aliasSort = SqlRenderer.Render(rows.UnionAll(localAlias), profile);
Check(aliasSort.Parameters is [{ Slot: var localSlot }] && localSlot == two.Id &&
    aliasSort.Sql.Contains("ORDER BY 1 DESC LIMIT 1", StringComparison.Ordinal), aliasSort.Sql);

var b = rows.Where(id.Ge(Sql.Literal(2L)));
var c = rows.Where(id.Eq(Sql.Literal(3L)));
var set = SqlRenderer.Render(rows.Except(b.Except(c)), profile);
Check(set.Sql.Contains("""EXCEPT SELECT "__korda_set_0"."__korda_c0" AS "Id" FROM (SELECT""", StringComparison.Ordinal)
    && !set.Sql.Contains('*') && !set.Sql.Contains("EXCEPT ("), set.Sql);
var local = SqlRenderer.Render(rows.UnionAll(rows.OrderBy(id.Desc()).Limit(1)), profile);
Check(local.Sql.Contains("""ORDER BY "u"."id" DESC LIMIT @p0) AS "__korda_set_0" """.TrimEnd(), StringComparison.Ordinal) &&
    local.Parameters is [{ Type.Id.Value:"int32" }], local.Sql);
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(rows.ExceptAll(c), profile));
var insert = Sql.InsertInto(users, id, name).FromSelect(Sql.Select(id, name).From(users));
var upsert = SqlRenderer.Render(insert.OnAnyUniqueKey().DoNothing(), profile);
var defaultConflict = Sql.InsertInto(Table.Define(Sql.Name("defaults"))).DefaultValues().OnAnyUniqueKey().DoNothing();
var defaultError = Reject("KORM-DIALECT-004", () => SqlRenderer.Render(defaultConflict, profile));
Check(defaultError.Profile == profile && defaultError.ExpressionPath == "Insert.Conflict" &&
    defaultError.Message == "Conflict policy 'DefaultValuesConflict' cannot preserve its declared target on 'Sqlite'.", defaultError.Message);
Check(upsert.Sql.Contains("WHERE 1 ON CONFLICT DO NOTHING", StringComparison.Ordinal) && upsert.Parameters.IsEmpty, upsert.Sql);
Reject("KORM-DIALECT-004", () => SqlRenderer.Render(insert.OnAnyUniqueKey().DoUpdate(Sql.Set(id, Sql.Excluded(id))), profile));
var change = Sql.Update(users).Set(name, Sql.Value("newName", SqlTypes.Text)).Where(id.Eq(1L));
var returning = SqlRenderer.Render(change.Returning(Sql.Project<(long,string)>(id.As("Id"), name.As("Name"))), profile);
Check(returning.Sql.EndsWith(""" RETURNING "id" AS "Id", "name" AS "Name" """.TrimEnd(), StringComparison.Ordinal)
    && returning.Result.Columns is [{ Alias:"Id", Type.Id.Value:"int64" }, { Alias:"Name", Type.Id.Value:"text" }], returning.Sql);
var other = users.As("other");
Reject("KORM-DIALECT-005", () => SqlRenderer.Render(change.From(other).Returning(Sql.Project<long>(other.Column("id", SqlTypes.Int64))), profile));
void RejectScalar(string operation, Action render)
{
    var error = Reject("KORM-DIALECT-006", render);
    string path = operation + ".Query";
    Check(error.Profile == profile && error.Operation == operation && error.ExpressionPath == path &&
        error.Message == $"Lowering 'ScalarCardinality' cannot preserve evaluation semantics at '{path}'.", error.Message);
}
RejectScalar("Scalar", () => SqlRenderer.Render(Sql.Select(Sql.Scalar(rows)), profile));
RejectScalar("Scalar", () => SqlRenderer.Render(Sql.Select(Sql.Scalar(rows.Limit(1))), profile));
RejectScalar("Select.IsNull", () => SqlRenderer.Render(Sql.SelectOne().Where(rows.IsNull()), profile));
RejectScalar("Select.IsNotNull", () => SqlRenderer.Render(Sql.SelectOne().Where(rows.IsNotNull()), profile));
var scalar = SqlRenderer.Render(Sql.Select(Sql.Scalar(rows.LimitLiteral(1))), profile);
Check(scalar.Sql.Contains(" LIMIT 1)", StringComparison.Ordinal), scalar.Sql);
var aggregate = SqlRenderer.Render(Sql.Select(Sql.Scalar(Sql.Select(Sql.Count()).From(users))), profile);
Check(aggregate.Sql.Contains("COUNT(*)", StringComparison.OrdinalIgnoreCase), aggregate.Sql);
var money = users.Column("salary", SqlTypes.Decimal);
var low = Sql.Literal(2m);
var high = Sql.Literal(10m);
var first = Sql.Literal(1);
var second = Sql.Literal(2);
void RejectDecimal<T>(Field<T> field, string path)
{
    var error = Reject("KORM-TYPE-004", () => SqlRenderer.Render(Sql.Select(field), profile));
    Check(error.Operation == "Sqlite.Decimal" && error.ExpressionPath == path && error.Profile == profile, error.Message);
}
RejectDecimal(Sql.Greatest(low, high), "Function");
RejectDecimal(Sql.Least(low, high), "Function");
RejectDecimal(low.NullIf(high), "Function");
RejectDecimal(Sql.Field(low, high), "Function");
RejectDecimal(Sql.Decode(low, second, (high, first)), "Function");
RejectDecimal(Sql.Case(low, SqlTypes.Int32).When(high, first).Else(second), "Case");
var decimalChoice = SqlRenderer.Render(Sql.Select(Sql.Decode(first, high, (second, low)).As("v")), profile);
Check(decimalChoice.Result.Columns is [{ Type.Id.Value: "decimal" }], decimalChoice.Sql);
Check(SqlRenderer.Render(Sql.Select(Sql.Greatest(low)), profile).Sql == SqlRenderer.Render(Sql.Select(low), profile).Sql,
    "An extremum with a single decimal operand has no comparison.");
Reject("KORM-TYPE-004", () => SqlRenderer.Render(rows.Where(money.Eq(1m)), profile));
Reject("KORM-TYPE-004", () => SqlRenderer.Render(rows.OrderBy(money.Asc()), profile));
Reject("KORM-TYPE-004", () => SqlRenderer.Render(Sql.Select(Sql.Sum(money)).From(users), profile));
Reject("KORM-TYPE-004", () => SqlRenderer.Render(Sql.Select(Sql.Avg(id)).From(users), profile));
var literal = SqlRenderer.Render(Sql.Select(Sql.Literal(new byte[]{0, 255}, SqlTypes.Binary).As("b"),
    Sql.Literal(true).As("yes"), Sql.Literal(0.12500m).As("decimal")), profile);
Check(literal.Sql == """SELECT X'00FF' AS "b", 1 AS "yes", '0.125' AS "decimal" """.TrimEnd(), literal.Sql);
var lateral = Sql.Lateral(Sql.Select(Sql.Literal(1).As("v")).AsTable("values"));
RejectFeature("LATERAL", "Relation.Lateral", () => SqlRenderer.Render(Sql.SelectOne().From(lateral), profile));
RejectFeature("text literal containing U+0000", "Literal.Value", () => SqlRenderer.Render(Sql.Select(Sql.Literal("a\0b")), profile));
RejectFeature("pg.jsonb", "Parameter.Type", () => SqlRenderer.Render(Sql.Select(Sql.Value(Sql.Jsonb("{}"))), profile));
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Value((JsonbText?)null)), profile));
var json = SqlRenderer.Render(Sql.Select(Sql.JsonArrayAgg(Sql.JsonArray(id,name)).OrderBy(id.Asc(), seq.Asc()).As("rows")).From(users), profile);
Check(json.Sql.Contains("json_group_array(", StringComparison.OrdinalIgnoreCase) && json.Sql.Contains("ORDER BY", StringComparison.Ordinal), json.Sql);

var filtered = SqlRenderer.Render(Sql.Select(Sql.Count().FilterWhere(score.Ge(two)).As("n")).From(users), profile);
Check(filtered.Parameters is [{ Name: "p0" }] && filtered.Sql.Contains("FILTER (WHERE", StringComparison.OrdinalIgnoreCase), filtered.Sql);
var order = Sql.Window().OrderBy(id.Asc()).GroupsBetween(WindowBound.Preceding(1), WindowBound.CurrentRow).Exclude(WindowExclusion.Ties).As("w");
var framed = SqlRenderer.Render(Sql.Select(Sql.Sum(score).Over("w").As("s")).From(users).Window(order), profile);
Check(framed.Sql.Contains("GROUPS BETWEEN 1 PRECEDING AND CURRENT ROW EXCLUDE TIES"), framed.Sql);
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(rows.ForUpdate(), profile));
var rank = Sql.RowNumber().Over(Sql.Window().PartitionBy(score).OrderBy(id.Asc()));
var qualified = SqlRenderer.Render(rows.Qualify(rank.Le(1L)).OrderBy(id.Asc()), profile);
Check(qualified.Result.Columns is [{ Alias: "Id" }] && qualified.AppliedRuleIds.Contains("qualify.window-filter"), qualified.Sql);
var distinct = SqlRenderer.Render(rows.DistinctOn(score).OrderBy(score.Asc(),id.Asc()), profile);
Check(distinct.AppliedRuleIds.Contains("distinct-on.row-number") && distinct.Result.Columns is [{ Alias: "Id" }], distinct.Sql);
var create = SqlRenderer.Render(Sql.CreateTable("pc05").Column("id", SqlTypes.Int64).ToCommand(), profile);
var drop = SqlRenderer.Render(Sql.DropTable("pc05").ToCommand(), profile);
Reject("KORM-DIALECT-004", () => SqlRenderer.Render(Sql.AlterTable("pc05").AlterColumn(Sql.Name("id")).SetNotNull().ToCommand(), profile));

var child = Table.Define(Sql.Name("children"), [new(["id"], true, true)]).As("c");
var childId = child.Column("id", SqlTypes.Int64);
var parentId = child.Column("parent", SqlTypes.Int64);
var maybe = Nested.Optional(Sql.Project<long>(childId.As("value")), childId);
var items = Nested.Collect(Sql.Select(childId).From(child).Where(parentId.Eq(id)).OrderBy(childId.Asc()));
var nested = SqlRenderer.Render(Sql.Select(Sql.Project<object>(id.As("Id"), maybe.As("maybe"), items.As("items")))
    .From(users).Join(child, parentId.Eq(id), JoinKind.Left).OrderBy(id.Asc()), profile);
Check(nested.Result.Members is [{ Kind: ResultMemberKind.Scalar }, { Kind: ResultMemberKind.OptionalRow, Width: 2 },
    { Kind: ResultMemberKind.Collection, Width: 1 }] && nested.Result.Columns[^1].ConversionId == "nested.payload.utf8", nested.Sql);

var volatileKey = Sql.Rand();
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(rows.DistinctOn(volatileKey).OrderBy(volatileKey.Asc()), profile));
var document = users.Column("doc", SqlTypes.Nullable(AdvancedTypeCatalog.Json));
var jsonNulls = SqlRenderer.Render(Sql.Select(Korda.Orm.Json.Value(document, JsonPath.Property("n")).As("v"))
    .From(users).OrderBy(id.Asc()), profile);
var unknown = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
var rhs = Sql.Select(unknown);
var truth = SqlRenderer.Render(Sql.Select(Sql.Case().When(Sql.Literal<int?>(2, SqlTypes.NullableInt32).Gt(Sql.Any(rhs)), Sql.Literal(1))
    .When(Sql.Literal<int?>(2, SqlTypes.NullableInt32).Gt(Sql.Any(rhs)).Not(), Sql.Literal(0)).Else(Sql.Literal(-1)).As("truth")), profile);
var collision = users.As("__korda_set_0");
var collisionId = collision.Column("id", SqlTypes.Int64);
var aliased = Sql.Select(collisionId.As("Id")).From(collision);
var reservedAlias = SqlRenderer.Render(aliased.Except(b.Except(c)), profile);
Check(reservedAlias.Sql.Contains("AS \"__korda_set_1\""), reservedAlias.Sql);

var oracleName = Sql.Param("name", SqlTypes.Text);
var oracle = SqlRenderer.Render(rows.Where(name.Eq(oracleName)).OrderBy(id.Asc()), profile);
Check(oracle.Parameters is [{ Slot: var oracleSlot, Ordinal: 0, ElementIndex: -1, Name: "p0", Type.Id.Value: "text" }]
    && oracleSlot == oracleName.Id && oracle.Result.Columns is [{ Ordinal: 0, Alias: "Id", Type.Id.Value: "int64" }], "ORACLE-PARAM-03 layout");
MetadataCases.Run(profile);
if (args is [var output])
{
    FixtureLayout.Write(output, "repeat", repeated.Parameters, repeated.Result);
    FixtureLayout.Write(output, "offset", offset.Parameters, offset.Result);
    FixtureLayout.Write(output, "set-right", set.Parameters, set.Result);
    FixtureLayout.Write(output, "local-limit", local.Parameters, local.Result);
    FixtureLayout.Write(output, "insert-select", upsert.Parameters, null);
    FixtureLayout.Write(output, "returning", returning.Parameters, returning.Result);
    FixtureLayout.Write(output, "json-order", json.Parameters, json.Result);
    FixtureLayout.Write(output, "json-null", jsonNulls.Parameters, jsonNulls.Result);
    FixtureLayout.Write(output, "nested", nested.Parameters, nested.Result);
    foreach (var (key, sql) in new[] { ("repeat", repeated.Sql), ("offset", offset.Sql), ("set-right", set.Sql),
        ("local-limit", local.Sql), ("insert-select", upsert.Sql), ("returning", returning.Sql), ("json-order", json.Sql),
        ("filter",filtered.Sql), ("frame",framed.Sql), ("qualify",qualified.Sql), ("distinct",distinct.Sql),
        ("ddl-create",create.Sql), ("ddl-drop",drop.Sql), ("nested",nested.Sql), ("json-null",jsonNulls.Sql), ("unknown",truth.Sql), ("oracle-param-03",oracle.Sql) })
        File.WriteAllText(Path.Combine(output, key + ".sql"), sql);
}
Console.WriteLine("SQLite native profile, physical layout, compound queries, conflicts, RETURNING, decimal, scalar cardinality and JSON passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static KordaOrmException Reject(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException error)
    {
        if (error.Code == code) return error;
        throw new InvalidOperationException($"Expected {code}, received {error.Code} at {error.Operation}.", error);
    }
    throw new InvalidOperationException("Expected pre-emission diagnostic " + code);
}
