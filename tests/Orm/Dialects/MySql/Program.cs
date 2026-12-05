using System.Runtime.CompilerServices;
using Korda.Orm;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
var profile = MySqlProfile.Create(0);
var users = Table.Define(Sql.Name("users"));
var u = users.As("u");
var id = u.Column("id", SqlTypes.Int64);
var score = u.Column("score", SqlTypes.Int64);
var nullableScore = u.Column("score", SqlTypes.NullableInt64);
var n = Sql.Param("n", SqlTypes.Int64);
var aliasedInsert = Sql.InsertInto(u, id).Values(Sql.Value(7L, SqlTypes.Int64));
var aliasError = Fail("KORM-DIALECT-001", () => SqlRenderer.Render(aliasedInsert, profile));
Check(aliasError.Profile == profile && aliasError.ExpressionPath == "Insert.Target.Alias" &&
    aliasError.Message == "Feature 'InsertTargetAlias' is not supported by profile 'MySql'.", aliasError.Message);
var keyedTable = Table.Define(Sql.Name("keyed"), [new(["id"], true, true)]);
var keyedId = keyedTable.Column("id", SqlTypes.Int64);
var keyedMerge = Sql.MergeInto(keyedTable, keyedId).Key(keyedId).Values(7L);
var keyError = Fail("KORM-DIALECT-004", () => SqlRenderer.Render(keyedMerge, profile));
Check(keyError.Profile == profile && keyError.ExpressionPath == "KeyedMerge.Keys" &&
    keyError.Message == "Conflict policy 'KeyedMerge' cannot preserve its declared target on 'MySql'.", keyError.Message);
var unsafeSort = Sql.Rand().Asc().NullsLast();
var orderingError = Fail("KORM-DIALECT-006", () => SqlRenderer.Render(
    Sql.Select(id).From(u).OrderBy(id.Asc(), unsafeSort), profile));
Check(orderingError.Operation == "order.nulls" && orderingError.Profile == profile &&
    orderingError.ExpressionPath == "OrderBy[1].Expression" &&
    orderingError.Message == "Lowering 'order.nulls' cannot preserve evaluation semantics at 'OrderBy[1].Expression'.", orderingError.Message);
var orderedWindow = Sql.Window().OrderBy(id.Asc(), unsafeSort);
var windowError = Fail("KORM-DIALECT-006", () => SqlRenderer.Render(Sql.Select(Sql.RowNumber().Over(orderedWindow)).From(u), profile));
Check(windowError.ExpressionPath == "Window.OrderBy[1].Expression" &&
    windowError.Message == "Lowering 'order.nulls' cannot preserve evaluation semantics at 'Window.OrderBy[1].Expression'.", windowError.Message);
var projectedRandom = Sql.Rand().As("observed");
var projectedSort = Sql.Select(id, projectedRandom).From(u);
var projectedLast = SqlRenderer.Render(projectedSort.OrderBy(projectedRandom.Asc().NullsLast()), profile);
Check(projectedLast.Sql.EndsWith("ORDER BY 2 ASC", StringComparison.Ordinal) &&
    projectedLast.Sql.Split("RAND()", StringSplitOptions.None).Length == 2, "sort the projected random value once");
var projectedRank = Sql.RowNumber().Over(Sql.Window().OrderBy(id.Asc())).As("ranked");
var rankedSort = SqlRenderer.Render(Sql.Select(projectedRank).From(u).OrderBy(projectedRank.Desc().NullsFirst()), profile);
Check(rankedSort.Sql.EndsWith("ORDER BY 1 DESC", StringComparison.Ordinal), "order by a projected non-null window rank");
Fail("KORM-DIALECT-006", () => SqlRenderer.Render(Sql.Select(id.As("observed")).From(u)
    .OrderBy(projectedRandom.Asc().NullsLast()), profile));
var query = Sql.Select(id.As("Id")).From(u);
var repeat = SqlRenderer.Render(query.Where(score.Ge(n).Or(id.Eq(n))).OrderBy(id.Asc()), profile);
Snapshot("mysql-repeat", repeat.Sql,
    "SELECT `u`.`id` AS `Id` FROM `users` AS `u` WHERE (`u`.`score` >= @p0 OR `u`.`id` = @p1) ORDER BY `u`.`id` ASC");
Check(repeat.Parameters is [{ Ordinal: 0, Name: "p0" }, { Ordinal: 1, Name: "p1" }] &&
    repeat.Parameters.All(p => p.Slot == n.Id && p.Type == SqlTypes.Int64.Descriptor), "repeat layout");
Check(repeat.Result.Columns is [{ Ordinal: 0, Alias: "Id" }], "result shape");
var oracleQuery = SqlRenderer.Render(query.Where(id.Eq(n).Or(id.Eq(n))).OrderBy(id.Asc()), profile);
Snapshot("oracle-param-01", oracleQuery.Sql,
    "SELECT `u`.`id` AS `Id` FROM `users` AS `u` WHERE (`u`.`id` = @p0 OR `u`.`id` = @p1) ORDER BY `u`.`id` ASC");
Check(oracleQuery.Parameters.SequenceEqual(repeat.Parameters), "oracle repeated bind layout");
var sorted = SqlRenderer.Render(query.OrderBy(nullableScore.Asc().NullsLast(), id.Asc()), profile);
Snapshot("mysql-null-order", sorted.Sql,
    "SELECT `u`.`id` AS `Id` FROM `users` AS `u` ORDER BY (`u`.`score` IS NULL) ASC, `u`.`score` ASC, `u`.`id` ASC");
var nullable = Sql.Param("n", SqlTypes.NullableInt64);
Snapshot("mysql-null-safe", SqlRenderer.Render(query.Where(nullableScore.IsNotDistinctFrom(nullable)), profile).Sql,
    "SELECT `u`.`id` AS `Id` FROM `users` AS `u` WHERE (`u`.`score` <=> @p0)");
Snapshot("mysql-ordinary-null", SqlRenderer.Render(query.Where(nullableScore.Eq(nullable)), profile).Sql,
    "SELECT `u`.`id` AS `Id` FROM `users` AS `u` WHERE `u`.`score` = @p0");
var zero = SqlRenderer.Render(query.Limit(0), profile);
Check(zero.Sql.EndsWith(" LIMIT @p0", StringComparison.Ordinal) &&
    zero.Parameters is [{ Type.Id.Value: "int32" }], "limit zero layout");
var offset = SqlRenderer.Render(query.Offset(3), profile);
Check(offset.Sql.EndsWith(" LIMIT 18446744073709551615 OFFSET @p0", StringComparison.Ordinal), offset.Sql);

var userId = users.Column("id", SqlTypes.Int64);
var userName = users.Column("name", SqlTypes.Text);
var userScore = users.Column("score", SqlTypes.Int64);
var email = users.Column("email", SqlTypes.Text);
var insert = Sql.InsertInto(users, userId, userName, userScore, email)
    .Values(Sql.Value(1L, SqlTypes.Int64), Sql.Value("Ada", SqlTypes.Text),
        Sql.Value(10L, SqlTypes.Int64), Sql.Value("a", SqlTypes.Text));
var upsert = SqlRenderer.Render(insert.OnAnyUniqueKey().DoUpdate(Sql.Set(userName, Sql.Excluded(userName))), profile);
Snapshot("mysql-upsert", upsert.Sql,
    "INSERT INTO `users` (`id`, `name`, `score`, `email`) VALUES (@p0, @p1, @p2, @p3) AS `__korda_new_0` ON DUPLICATE KEY UPDATE `name` = `__korda_new_0`.`name`");
Fail("KORM-DIALECT-004", () => SqlRenderer.Render(insert.OnConflict(userId).DoNothing(), profile));
var update = Sql.Update(users).Set(userScore, userScore.Add(1L)).AllRows();
Check(SqlRenderer.Render(update, profile).Sql.StartsWith("UPDATE `users` SET `score` =", StringComparison.Ordinal), "self assignment");
Fail("KORM-DIALECT-007", () => SqlRenderer.Render(Sql.Update(users).Set(userScore, userId).Set(userId, userScore).AllRows(), profile));
Fail("KORM-DIALECT-007", () => SqlRenderer.Render(Sql.Update(users).Set(userId, 1L).Set(userScore, userId.Add(1L)).AllRows(), profile));
var returning = Sql.Project<long>(userId.As("Id"));
Fail("KORM-DIALECT-005", () => SqlRenderer.Render(insert.Returning(returning), profile));
Fail("KORM-DIALECT-005", () => SqlRenderer.Render(update.Returning(returning), profile));
Fail("KORM-DIALECT-005", () => SqlRenderer.Render(Sql.DeleteFrom(users).AllRows().Returning(returning), profile));

foreach (var mode in new[] { 0, 1, 2 })
{
    var actual = MySqlProfile.Create(mode);
    Check(actual.MinimumVersion == new Version(8, 4, 0) && actual.MaximumExclusive == new Version(8, 5, 0) &&
        actual.Placeholders == PlaceholderStyle.Named && actual.Family == DatabaseFamily.MySql, "profile interval");
    Fail("KORM-SCOPE-002", () => SqlRenderer.Render(Sql.Select(id.As("Id"), id.As("id")).From(u), actual));
    var other = users.As("U");
    var joined = query.CrossJoin(other);
    if (mode == 0) Check(SqlRenderer.Render(joined, actual).Sql.EndsWith("CROSS JOIN `users` AS `U`", StringComparison.Ordinal), "case-sensitive aliases");
    else Fail("KORM-SCOPE-002", () => SqlRenderer.Render(joined, actual));
}
var invalidCaseMode = Fail("KORM-DIALECT-003", () => MySqlProfile.Create(3));
Check(invalidCaseMode.Operation == "lower_case_table_names" && invalidCaseMode.ExpressionPath == "Profile.Settings.lower_case_table_names" &&
    invalidCaseMode.Message == "Profile setting 'lower_case_table_names' must be '0, 1 or 2'.", invalidCaseMode.Message);
foreach (var key in profile.Settings.Keys.Where(key => key != "command_transport"))
{
    var changed = profile with { Settings = profile.Settings.Remove(key) };
    var error = Fail("KORM-DIALECT-003", () => SqlRenderer.Render(query, changed));
    string required = key == "lower_case_table_names" ? "0, 1 or 2" : profile.Settings[key];
    Check(error.Operation == key && error.Profile == changed && error.ExpressionPath == "Profile.Settings." + key &&
        error.Message == $"Profile setting '{key}' must be '{required}'.", error.Message);
}
var missingTransport = profile with { Settings = profile.Settings.Remove("command_transport") };
var transportError = Fail("KORM-DIALECT-001", () => SqlRenderer.Render(query, missingTransport));
Check(transportError.Operation == "mysql.transport" && transportError.Profile == missingTransport &&
    transportError.ExpressionPath == "Profile.Settings.command_transport" &&
    transportError.Message == "Feature 'mysqlconnector.text' is not supported by profile 'MySql'.", transportError.Message);
Fail("KORM-DIALECT-001", () => SqlRenderer.Render(query, profile with { Settings = profile.Settings.SetItem("command_transport", "prepared") }));
Fail("KORM-DIALECT-001", () => SqlRenderer.Render(query, profile with { MinimumVersion = new Version(8,3,99) }));
Fail("KORM-DIALECT-001", () => SqlRenderer.Render(query, profile with { MaximumExclusive = new Version(8,5,1) }));
var quoted = Table.Define(Sql.Name("s.x", "ta`ble"));
var column = quoted.Column("q'`x", SqlTypes.Int32);
Snapshot("mysql-identifiers", SqlRenderer.Render(Sql.Select(column.As("co`l")).From(quoted), profile).Sql,
    "SELECT `ta``ble`.`q'``x` AS `co``l` FROM `s.x`.`ta``ble`");
Snapshot("mysql-literal", SqlRenderer.Render(Sql.Select(Sql.Literal("a'\\b").As("s"),
    Sql.Literal(new byte[] { 0, 255 }, SqlTypes.Binary).As("b")), profile).Sql,
    "SELECT 'a''\\b' AS `s`, X'00FF' AS `b`");
var captured = SqlRenderer.RenderAndBind(Sql.Select(Sql.Value("a'\\\0b", SqlTypes.Text).As("s")), profile);
Check(captured.Template.Sql == "SELECT @p0 AS `s`", "captured text");
Fail("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Literal("a\0b")), profile));
Fail("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(u.Column("pg", AdvancedTypeCatalog.Jsonb)).From(u), profile));
var castError = Fail("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Literal(true).Cast(SqlTypes.Boolean)), profile));
Check(castError.Operation == "mysql.cast" && castError.Profile == profile && castError.ExpressionPath == "Cast.Type" &&
    castError.Message == "Feature 'CAST(boolean)' is not supported by profile 'MySql'.", castError.Message);

Fail("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(u.Column("clock", SqlTypes.OffsetTime)).From(u), profile));
var unsupportedClock = Sql.Select(Sql.Value(Sql.Param("clock", SqlTypes.NullableOffsetTime)));
var unsupportedField = Sql.Select(u.Column("clock", SqlTypes.OffsetTime)).From(u);
foreach (var (node, storagePath) in new[] { (unsupportedClock.Node, "Parameter.Type"), (unsupportedField.Node, "Column.Type") })
{
    var error = Fail("KORM-DIALECT-001", () => profile.Rules!.Lower(node, profile));
    Check(error.Operation == "mysql.type" && error.Profile == profile && error.ExpressionPath == storagePath &&
        error.Message == "Feature 'timetz' is not supported by profile 'MySql'.", error.Message);
}
var literalError = Fail("KORM-DIALECT-001", () => SqlRenderer.Render(Sql.Select(Sql.Literal(new DateOnly(999, 12, 31), SqlTypes.Date)), profile));
Check(literalError.Operation == "mysql.literal.date" && literalError.ExpressionPath == "Literal.Value" && literalError.Profile == profile &&
    literalError.Message == "Feature 'mysql.literal.date' is not supported by profile 'MySql'.", literalError.Message);
var clockError = Fail("KORM-DIALECT-001", () => SqlRenderer.Render(unsupportedClock, profile));
Check(clockError.Operation == "mysql.type" && clockError.Profile == profile && clockError.ExpressionPath == "Parameter.Type" &&
    clockError.Message == "Feature 'timetz' is not supported by profile 'MySql'.", clockError.Message);

var list = Sql.ListParam("ids", SqlTypes.Int64);
Fail("KORM-DIALECT-002", () => SqlRenderer.Render(query.Where(id.In(list)), profile, RenderShape.Empty.WithList(list, 65536)));
var ranked = SqlRenderer.Render(query.DistinctOn(id).OrderBy(id.Asc()), profile);
Check(ranked.AppliedRuleIds.Contains("distinct-on.row-number") && ranked.Result.Columns is [{ Alias: "Id" }], "DISTINCT ON rewrite");
var child = Table.Define(Sql.Name("child"), [new(["seq"], true, true)]);
var seq = child.Column("seq", SqlTypes.Int32);
var childId = child.Column("id", SqlTypes.Int64);
var children = Sql.Select(Sql.Project<Row<long,string,long?>>(childId, child.Column("name", SqlTypes.Text),
        child.Column("score", SqlTypes.NullableInt64))).From(child)
    .Where(child.Column("parent", SqlTypes.Int64).Eq(id)).OrderBy(childId.Asc(), seq.Asc());
var nested = SqlRenderer.Render(Sql.Select(Nested.Collect(children, new NestedOptions(4096,16,8)).As("items")).From(u).OrderBy(id.Asc()), profile);
Check(nested.Result.Columns is [{ Type.Id.Value: "json", ConversionId: "nested.payload.utf8" }] &&
    nested.Result.Members is [{ Kind: ResultMemberKind.Collection, Nested.JsonMembers.Length: 3 }] &&
    nested.Sql.Contains("ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING", StringComparison.OrdinalIgnoreCase), "ordered collection shape");
if (args is [var directory]) File.WriteAllText(Path.Combine(directory, "mysql-window-multiset.sql"), nested.Sql);
CoverageCases.Run(profile, args.Length == 1 ? args[0] : null);
Console.WriteLine("MySQL profile, SQL, parameter layouts, conflicts, refusals and nested JSON passed.");

void Snapshot(string name, string sql, string expected)
{
    Check(sql == expected, name + ": " + sql);
    if (args is [var directory]) File.WriteAllText(Path.Combine(directory, name + ".sql"), sql);
}
static void Check(bool success, string detail)
{
    if (!success) throw new InvalidOperationException(detail);
}
static KordaOrmException Fail(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException error) when (error.Code == code) { return error; }
    throw new InvalidOperationException("Expected " + code);
}
