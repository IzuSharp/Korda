using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
var profile = MariaDbProfile.Create(0);
var users = Table.Define(Sql.Name("users"), [new(["id"], true, true)]);
var id = users.Column("id", SqlTypes.Int64);
var name = users.Column("name", SqlTypes.Text);
var score = users.Column("score", SqlTypes.NullableInt32);
var email = users.Column("email", SqlTypes.Text);
var u = users.As("u");
var uid = u.Column("id", SqlTypes.Int64);
var uscore = u.Column("score", SqlTypes.NullableInt32);
var slot = Sql.Param("id", SqlTypes.Int64);
var aliasedInsert = Sql.InsertInto(u, uid).Values(Sql.Value(7L, SqlTypes.Int64));
var aliasError = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(aliasedInsert, profile));
Check(aliasError.Profile == profile && aliasError.ExpressionPath == "Insert.Target.Alias" &&
    aliasError.Message == "Feature 'InsertTargetAlias' is not supported by profile 'MariaDb'.", aliasError.Message);
var keyedTable = Table.Define(Sql.Name("keyed"), [new(["id"], true, true)]);
var keyedId = keyedTable.Column("id", SqlTypes.Int64);
var keyedMerge = Sql.MergeInto(keyedTable, keyedId).Key(keyedId).Values(7L);
var keyError = Reject("KORM-DIALECT-004", () => SqlRenderer.Render(keyedMerge, profile));
Check(keyError.Profile == profile && keyError.ExpressionPath == "KeyedMerge.Keys" &&
    keyError.Message == "Conflict policy 'KeyedMerge' cannot preserve its declared target on 'MariaDb'.", keyError.Message);
var unsafeSort = Sql.Rand().Asc().NullsLast();
var orderingError = Reject("KORM-DIALECT-006", () => SqlRenderer.Render(
    Sql.Select(uid).From(u).OrderBy(uid.Asc(), unsafeSort), profile));
Check(orderingError.Operation == "order.nulls" && orderingError.Profile == profile &&
    orderingError.ExpressionPath == "OrderBy[1].Expression" &&
    orderingError.Message == "Lowering 'order.nulls' cannot preserve evaluation semantics at 'OrderBy[1].Expression'.", orderingError.Message);
var orderedWindow = Sql.Window().OrderBy(uid.Asc(), unsafeSort);
var windowError = Reject("KORM-DIALECT-006", () => SqlRenderer.Render(Sql.Select(Sql.RowNumber().Over(orderedWindow)).From(u), profile));
Check(windowError.ExpressionPath == "Window.OrderBy[1].Expression" &&
    windowError.Message == "Lowering 'order.nulls' cannot preserve evaluation semantics at 'Window.OrderBy[1].Expression'.", windowError.Message);
var orderedMultiset = Sql.MultisetAgg(uid).OrderBy(uid.Asc(), unsafeSort);
var aggregateError = Reject("KORM-DIALECT-006", () => SqlRenderer.Render(Sql.Select(orderedMultiset).From(u), profile));
Check(aggregateError.ExpressionPath == "WithinGroup[1].Expression", aggregateError.Message);
var projectedRandom = Sql.Rand().As("observed");
var projectedSort = Sql.Select(uid, projectedRandom).From(u);
var projectedLast = SqlRenderer.Render(projectedSort.OrderBy(projectedRandom.Asc().NullsLast()), profile);
Check(projectedLast.Sql.EndsWith("ORDER BY 2 ASC", StringComparison.Ordinal) &&
    projectedLast.Sql.Split("RAND()", StringSplitOptions.None).Length == 2, "sort the projected random value once");
var projectedRank = Sql.RowNumber().Over(Sql.Window().OrderBy(uid.Asc())).As("ranked");
var rankedSort = SqlRenderer.Render(Sql.Select(projectedRank).From(u).OrderBy(projectedRank.Desc().NullsFirst()), profile);
Check(rankedSort.Sql.EndsWith("ORDER BY 1 DESC", StringComparison.Ordinal), "order by a projected non-null window rank");
var hintedOrder = SqlRenderer.Render(projectedSort.Hint(profile, "/* projected */").OrderBy(projectedRandom.Desc().NullsFirst()), profile);
Check(hintedOrder.Sql.Contains("/* projected */", StringComparison.Ordinal) &&
    hintedOrder.Sql.EndsWith("ORDER BY 2 DESC", StringComparison.Ordinal), "hinted SELECT retains the projected order key");
var projection = Sql.Select(uid.As("Id")).From(u);
var repeat = SqlRenderer.Render(projection.Where(uid.Eq(slot).Or(uid.Gt(slot))), profile);
Check(repeat.Parameters.Select(p => (p.Slot, p.Name)).SequenceEqual([(slot.Id, "p0"), (slot.Id, "p1")])
    && repeat.Parameters.All(p => p.Type == SqlTypes.Int64.Descriptor), "Repeated Int64 parameter layout");
Save("repeat", repeat.Sql);
var sorted = SqlRenderer.Render(projection.OrderBy(uscore.Asc().NullsLast(), uid.Asc()), profile);
Check(sorted.Sql == "SELECT `u`.`id` AS `Id` FROM `users` AS `u` ORDER BY (`u`.`score` IS NULL) ASC, `u`.`score` ASC, `u`.`id` ASC", sorted.Sql);
Save("sort", sorted.Sql);
var restored = SqlTemplates.FromCompiled<long>(repeat.Id, repeat.Sql, repeat.Profile, repeat.Parameters,
    repeat.ListParameters, repeat.Result, "0.4.0", repeat.AppliedRuleIds);
Check(restored.Id == repeat.Id && restored.Parameters.SequenceEqual(repeat.Parameters) &&
    restored.Result.Columns.SequenceEqual(repeat.Result.Columns), "Compiled layout restoration");

var insert = Sql.InsertInto(users, id, name, score, email).Values(Sql.Value(1L, SqlTypes.Int64),
    Sql.Value("Ada2", SqlTypes.Text), Sql.Value((int?)99, SqlTypes.NullableInt32), Sql.Value("a", SqlTypes.Text));
const string insertSql = "INSERT INTO `users` (`id`, `name`, `score`, `email`) VALUES (@p0, @p1, @p2, @p3)";
var upsert = SqlRenderer.Render(insert.OnAnyUniqueKey().DoUpdate(Sql.Set(name, Sql.Excluded(name))), profile);
Check(upsert.Sql == insertSql + " ON DUPLICATE KEY UPDATE `name` = VALUES(`name`)", upsert.Sql);
Save("upsert", upsert.Sql);
var returning = Sql.Project<Row<long,string>>(id.As("Id"), name.As("Name"));
var added = SqlRenderer.Render(insert.Returning(returning), profile);
Check(added.Sql == insertSql + " RETURNING `id` AS `Id`, `name` AS `Name`" &&
    added.Result.Columns.Select(c => c.Alias).SequenceEqual(["Id", "Name"]), added.Sql);
Save("insert", added.Sql);
var delete = Sql.DeleteFrom(users).Where(id.Eq(slot));
var removed = SqlRenderer.Render(delete.Returning(Sql.Project<long>(id.As("Id"))), profile);
Check(removed.Sql.EndsWith(" RETURNING `id` AS `Id`", StringComparison.Ordinal), removed.Sql);
Save("delete", removed.Sql);
Reject("KORM-DIALECT-005", () => SqlRenderer.Render(Sql.Update(users).Set(name, email).AllRows().Returning(returning), profile));
Reject("KORM-DIALECT-005", () => SqlRenderer.Render(delete.Using(u).Returning(returning), profile));
Reject("KORM-DIALECT-007", () => SqlRenderer.Render(Sql.Update(users).Set(name, email).Set(email, name).AllRows(), profile));
_ = SqlRenderer.Render(Sql.Update(users).Set(name, name).AllRows(), profile);
Reject("KORM-DIALECT-004", () => SqlRenderer.Render(insert.OnConflict(id).DoNothing(), profile));

var cte = Sql.Cte("source", Sql.Select(Sql.Literal(1).As("n")));
var reference = cte.As("s");
var fromCte = Sql.Select(reference.Column("n", SqlTypes.Int32)).From(reference);
_ = SqlRenderer.Render(fromCte.With(cte), profile);
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(fromCte.With(cte.Materialize(CteMaterialization.Materialized)), profile));
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(delete.With(cte), profile));
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Update(users).Set(name, email).AllRows().With(cte), profile));
foreach (var setting in new[] { "ORACLE", "SIMULTANEOUS_ASSIGNMENT", "HIGH_NOT_PRECEDENCE", "EMPTY_STRING_IS_NULL",
    "NO_BACKSLASH_ESCAPES", "ONLY_FULL_GROUP_BY", "STRICT_TRANS_TABLES", "time_zone", "character_set_connection" })
    Reject("KORM-DIALECT-003", () => SqlRenderer.Render(projection, profile with { Settings = profile.Settings.Remove(setting) }));

var ids = Sql.ListParam("ids", SqlTypes.Int64);
Reject("KORM-DIALECT-002", () => SqlRenderer.Render(projection.Where(uid.In(ids)), profile, RenderShape.Empty.WithList(ids, 65536)));
Reject("KORM-DIALECT-003", () => SqlRenderer.Render(projection, profile with { MaximumExclusive = new(12, 0) }));
foreach (var (minimum, maximum) in new[] { (new Version(11, 8), new Version(11, 8, 0)), (new Version(11, 8, 0), new Version(11, 8, 0, 0)) })
{
    var empty = profile with { MinimumVersion = minimum, MaximumExclusive = maximum };
    try { SqlRenderer.Render(projection, empty); throw new InvalidOperationException("An empty version interval produced SQL."); }
    catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-003" && error.Operation == "profile.version" &&
        error.Profile == empty && error.ExpressionPath == "Profile.MaximumExclusive" &&
        error.Message == "Profile setting 'version' must be '[11.8.0,11.9.0)'.") { }
}
var patchInterval = profile with { MinimumVersion = new Version(11, 8), MaximumExclusive = new Version(11, 8, 1) };
Check(SqlRenderer.Render(projection, patchInterval).Sql == SqlRenderer.Render(projection, profile).Sql, "nonempty patch interval");
var castError = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Literal(true).Cast(SqlTypes.Boolean)), profile));
Check(castError.Operation == "mariadb.cast" && castError.Profile == profile && castError.ExpressionPath == "Cast.Type" &&
    castError.Message == "Feature 'CAST(boolean)' is not supported by profile 'MariaDb'.", castError.Message);
var unsupportedClock = Sql.Select(Sql.Value(Sql.Param("clock", SqlTypes.NullableOffsetTime)));
var unsupportedField = Sql.Select(u.Column("clock", SqlTypes.OffsetTime)).From(u);
foreach (var (node, storagePath) in new[] { (unsupportedClock.Node, "Parameter.Type"), (unsupportedField.Node, "Column.Type") })
{
    var error = Reject("KORM-DIALECT-001", () => profile.Rules!.Lower(node, profile));
    Check(error.Operation == "mariadb.type" && error.Profile == profile && error.ExpressionPath == storagePath &&
        error.Message == "Feature 'timetz' is not supported by profile 'MariaDb'.", error.Message);
}
var literalError = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Literal(new DateOnly(999, 12, 31), SqlTypes.Date)), profile));
Check(literalError.Operation == "mariadb.literal.date" && literalError.ExpressionPath == "Literal.Value" && literalError.Profile == profile &&
    literalError.Message == "Feature 'mariadb.literal.date' is not supported by profile 'MariaDb'.", literalError.Message);
var clockError = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(unsupportedClock, profile));
Check(clockError.Operation == "mariadb.type" && clockError.Profile == profile && clockError.ExpressionPath == "Parameter.Type" &&
    clockError.Message == "Feature 'timetz' is not supported by profile 'MariaDb'.", clockError.Message);
var missingTransport = profile with { Settings = profile.Settings.Remove("command_transport") };
var transportError = Reject("KORM-DIALECT-001", () => SqlRenderer.Render(projection, missingTransport));
Check(transportError.Operation == "command_transport" && transportError.Profile == missingTransport &&
    transportError.ExpressionPath == "Profile.Settings.command_transport" &&
    transportError.Message == "Feature 'mysqlconnector.text' is not supported by profile 'MariaDb'.", transportError.Message);
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(projection, profile with { Settings = profile.Settings.SetItem("command_transport", "prepared") }));
var outer = users.As("U");
var joined = projection.Join(outer, uid.Eq(outer.Column("id", SqlTypes.Int64)));
_ = SqlRenderer.Render(joined, profile);
foreach (int mode in new[] { 1, 2 }) Reject("KORM-SCOPE-002", () => SqlRenderer.Render(joined, MariaDbProfile.Create(mode)));
Reject("KORM-SCOPE-002", () => SqlRenderer.Render(Sql.Select(id.As("X"), name.As("x")).From(users), profile));
var literal = SqlRenderer.Render(Sql.Select(Sql.Literal(new byte[] { 0, 255 }, SqlTypes.Binary).As("b`q")), profile);
Check(literal.Sql == "SELECT X'00FF' AS `b``q`", literal.Sql);
var vendor = u.Column("doc", AdvancedTypeCatalog.Jsonb);
Reject("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(vendor).From(u), profile));
var date = SqlRenderer.Render(Sql.Select(Sql.Literal(new DateOnly(2024, 2, 29), SqlTypes.Date).As("day")), profile);
Check(date.Sql == "SELECT DATE '2024-02-29' AS `day`", date.Sql);
var json = users.Column("doc", AdvancedTypeCatalog.Json);
var path = SqlRenderer.Render(Sql.Select(id).From(users).Where(Json.Exists(json, JsonPath.Property("key"))), profile);
Check(path.Sql.Contains("JSON_CONTAINS_PATH(", StringComparison.Ordinal), path.Sql);

var children = Sql.Select(Sql.Project<Row<long,string,int?>>(id, name, score)).From(users).OrderBy(id.Asc());
var nested = SqlRenderer.Render(Sql.Select(Nested.Collect(children, new NestedOptions(4096, 16, 8)).As("items")), profile);
Check(nested.Result.Columns.Single().ConversionId == "nested.payload.utf8" &&
    nested.Sql.Contains("LEAST(4096, @@session.group_concat_max_len)", StringComparison.OrdinalIgnoreCase), nested.Sql);
Save("nested", nested.Sql);
ProfileRecipes.Check(profile, Save);
Console.WriteLine("MariaDB 11.8 profile, DML, occurrence order, literals and nested byte guard passed.");

void Save(string key, string sql)
{
    if (args is [var destination]) File.WriteAllText(Path.Combine(destination, key + ".sql"), sql);
}

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}

static KordaOrmException Reject(string code, Action render)
{
    try { render(); }
    catch (KordaOrmException error) when (error.Code == code) { return error; }
    throw new InvalidOperationException("Expected " + code);
}
