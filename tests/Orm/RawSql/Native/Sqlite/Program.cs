using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using RawFixture;

Require(!RuntimeFeature.IsDynamicCodeSupported);
await using var session = await SqliteSession.OpenAsync("Data Source=:memory:");
Require(Queries.Repeat(session, 3) == 6);
await DynamicStorageChecks.Run(session);
AnonymousBindingChecks.Run(session);
string requiredText = "shared";
Require(session.QuerySingle<string>("SELECT @sharedText", new { sharedText = requiredText }) == requiredText);
string sql = "SELECT '@age' AS Name, @age + @age AS Id /* @absent */";
var values = new Counting();
var result = await session.QueryAsync<Record>(sql, values);
Require(result.Single() == new Record(14, "@age") && values.Reads == 1);
var fluentRecord = Sql.Select(Sql.Project<Record>(
    Sql.Value(14, SqlTypes.Int32).As("Id"),
    Sql.Value("@age", SqlTypes.Text).As("Name"))).Single(session);
Require(fluentRecord == result.Single());
var stream = session.Stream<Record>(sql, values);
Require(values.Reads == 2);
Require(stream.First().Id == 14 && values.Reads == 2);
Fail("KORM-EXEC-004", () => stream.GetEnumerator());
Require(session.Query<Record>("SELECT 1 AS Id WHERE 0").Count == 0);
try { session.Query<Record>("SELECT 1 AS Id"); throw new Exception("Missing required alias accepted."); }
catch (KordaOrmException e) when (e.Code == "KORM-MAP-002") { }
Require(session.ExecuteScalar<int>("SELECT 42 AS FirstColumn, 7 AS ExtraColumn") == 42);
var empty = session.QueryFirstOrDefault<int>("SELECT 42 WHERE 0");
Require(empty == 0);
using (var reader = session.QueryMultiple("SELECT 4; SELECT 5"))
    Require(reader.ReadSingle<int>() == 4);
Require(session.QuerySingle<int>("SELECT 9") == 9);
var (one, two) = await session.QueryMultipleAsync<int,int>("SELECT @id; SELECT @id + 1", new { id = 10 });
Require(one.Single() == 10 && two.Single() == 11);
var command = session.Command(sql, values);
Require(command.Sql == sql && values.Reads == 3);
var data = new byte[] { 1, 2 };
var frozen = RawParameters.Empty.With("bytes", SqlTypes.Binary, data);
data[0] = 3;
Require(session.QuerySingle<byte[]>("SELECT @bytes", frozen).SequenceEqual(new byte[] { 1, 2 }));
Fail("KORM-RAW-004", () => session.Execute("SELECT ?", RawParameters.Empty.WithPosition(1, SqlTypes.Int32, 9)));
Fail("KORM-MAP-002", () => session.Query<int>("SELECT 1, 2"));
Fail("KORM-MAP-003", () => session.Query<int>("SELECT NULL"));
Require((await session.QuerySingleAsync<int?>("SELECT NULL")) == null);
Fail("KORM-MAP-002", () => session.Query<int>("SELECT 9 UNION ALL SELECT '9'"));
Fail("KORM-TYPE-005", () => session.Query<int>("SELECT 2147483648"));
Fail("KORM-MAP-002", () => session.Query<Record>("SELECT 1 AS Id, 2 AS ID"));
var before = values.Reads;
try
{
    _ = session.QueryAsync<Record>(sql, values, cancellationToken: new CancellationToken(true));
    throw new Exception("Pre-cancelled async facade returned a Task.");
}
catch (OperationCanceledException) { Require(values.Reads == before); }
await foreach (int number in session.StreamAsync<int>("SELECT 1 UNION ALL SELECT 2"))
{
    Require(number == 1);
    break;
}
Require(session.QuerySingle<int>("SELECT 9") == 9);
var recordArguments = new Arguments(42);
Require(session.QuerySingle<int>("SELECT @Id", recordArguments) == 42);
var rawText = session.Command("SELECT @v AS label", new { v = "second" });
var rawNumber = session.Command("SELECT @v AS n", new { v = 17L });
var (numbers, labels) = await BatchPlan.Create(rawNumber, rawText).QueryMultipleAsync<long, string>(session);
Require(numbers.Single() == 17L && labels.Single() == "second");
var fluent = SqlRenderer.RenderAndBind(Sql.Select(Sql.Value(23L, SqlTypes.Int64).As("n")), rawNumber.Profile).AsCommand();
Fail("KORM-GRID-BOUNDARY", () => BatchPlan.Create(session.Command("SELECT 17"), fluent).QueryMultiple(session));
var shape = ResultShape.Flat([new(0, "n", SqlTypes.Int64.Descriptor)]);
var declared = SqlTemplates.Declare<long>("SELECT 31 AS n", rawNumber.Profile, [], shape).Bind(ParameterValues.Empty).AsCommand();
var (firstDeclared, secondDeclared) = BatchPlan.Create(fluent, declared).QueryMultiple<long, long>(session);
Require(firstDeclared.Single() == 23 && secondDeclared.Single() == 31);
var faulty = new FailingParameter();
try { session.Execute("CREATE TABLE should_never_exist (id INTEGER)", faulty); throw new Exception("Getter failure was lost."); }
catch (FormatException) { Require(faulty.LaterReads == 0); }
Require(session.QuerySingle<int>("SELECT count(*) FROM sqlite_schema WHERE name = 'should_never_exist'") == 0);
Func<string, object?, CommandOptions?, ExecutionCommand> runtimeCommand = session.Command;
Fail("KORM-RAW-001", () => runtimeCommand("SELECT 1", new Unregistered(), null));
Require(session.QuerySingle<int>("SELECT @first", new { first = 7, unused = 4 }) == 7);
Require(session.QuerySingle<string?>("SELECT @value", RawParameters.Empty.With("value", SqlTypes.NullableText, null)) == null);
var elapsed = TimeSpan.FromTicks(-12_340);
var duration = RawParameters.Empty.With("duration", SqlTypes.DayToSecond, elapsed);
Require(session.QuerySingle<TimeSpan>("SELECT @duration", duration) == elapsed);
Require(session.QuerySingle<string>("SELECT typeof(@duration)", duration) == "integer");
Require(session.QuerySingle<long>("SELECT @duration", duration) == -1234);
var noDuration = RawParameters.Empty.With("duration", SqlTypes.NullableDayToSecond, null);
Require(session.QuerySingle<TimeSpan?>("SELECT @duration", noDuration) == null);
Fail("KORM-BIND-005", () => session.Execute("SELECT @duration",
    RawParameters.Empty.With("duration", SqlTypes.DayToSecond, TimeSpan.FromTicks(1))));
var ticks = SqlTypes.Define<TimeSpan>(SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: 7) }, static value => value);
Fail("KORM-DIALECT-001", () => session.Execute("SELECT @duration", RawParameters.Empty.With("duration", ticks, TimeSpan.Zero)));
Require(session.QuerySingle<int>("SELECT @Value", new ClosedArguments<int>(9)) == 9);
Require(session.QuerySingle<int>("SELECT @Value", new StructArguments(11)) == 11);
OrmSession? optionalSession = session;
Require(optionalSession?.QuerySingle<int>("SELECT @conditional", new { conditional = 8 }) == 8);
Require(session.QuerySingle<int>("SELECT @a - @b", new { a = 7, b = 3 }) == 4);
Require(session.QuerySingle<int>("SELECT @a - @b", new { b = 4, a = 7 }) == 3);
Require(session.QuerySingle<long>("SELECT @a - @b", new { a = 7L, b = 2 }) == 5);
string known = "value";
string? absent = null;
Require(session.QuerySingle<string?>("SELECT @shared", new { shared = known }) == known);
Require(session.QuerySingle<string?>("SELECT @shared", new { shared = absent }) == null);
var injected = "'; DROP TABLE stable; --";
Require(session.QuerySingle<string>("SELECT @payload AS value /* @unused */", new { payload = injected }) == injected);
session.Execute("CREATE TABLE nullable_column (value TEXT)");
session.Execute("INSERT INTO nullable_column VALUES (NULL)");
var dynamicRow = session.QuerySingle<DynamicRecord>("SELECT value FROM nullable_column");
Require(dynamicRow.Cells[0] is DynamicCell<string> { Value: null } && dynamicRow.Shape.Columns[0].Alias == "value");
Fail("KORM-MAP-002", () => session.QuerySingle<DynamicRecord>("SELECT NULL AS value"));
Fail("KORM-MAP-002", () => session.QuerySingle<DynamicRecord>("SELECT 1 AS a, 2 AS A"));
Fail("KORM-MAP-002", () => session.Query<Record>("SELECT 1 AS Id, 'name' AS Name, 3 AS Extra"));
try { session.Execute("SELECT missing_column"); throw new Exception("Expected a provider exception."); }
catch (Microsoft.Data.Sqlite.SqliteException) { Require(session.QuerySingle<int>("SELECT 21") == 21); }
await using (var borrowedConnection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:;Pooling=false"))
{
    await borrowedConnection.OpenAsync();
    var handle = borrowedConnection.Handle!;
    foreach (int flag in new[] { SQLitePCL.raw.SQLITE_DBCONFIG_DQS_DML, SQLitePCL.raw.SQLITE_DBCONFIG_DQS_DDL })
        Require(SQLitePCL.raw.sqlite3_db_config(handle, flag, 0, out _) == SQLitePCL.raw.SQLITE_OK);
    await using var probe = borrowedConnection.CreateCommand();
    probe.CommandText = "CREATE TABLE tx_rows (id INTEGER NOT NULL)";
    await probe.ExecuteNonQueryAsync();
    using var transaction = borrowedConnection.BeginTransaction();
    await using (var borrowed = await SqliteSession.BorrowAsync(borrowedConnection, transaction))
    {
        Require(await borrowed.ExecuteAsync("INSERT INTO tx_rows VALUES (@id)", new { id = 42 }) == 1);
        Require(await borrowed.QuerySingleAsync<int>("SELECT id FROM tx_rows") == 42);
    }
    transaction.Rollback();
    Require(borrowedConnection.State == System.Data.ConnectionState.Open);
    probe.CommandText = "SELECT count(*) FROM tx_rows";
    Require((long)(await probe.ExecuteScalarAsync())! == 0);
}

static void Fail(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    catch (InvalidOperationException e) when (Equals(e.Data["KordaCode"], code)) { return; }
    throw new Exception("Expected " + code);
}
static void Require(bool condition)
{
    if (!condition) throw new InvalidOperationException("Raw SQL observation failed.");
}
public sealed record Arguments(int Id);
public sealed record Record(int Id, string Name);
public sealed class Counting
{
    [DbIgnore] public int Reads { get; private set; }
    [DbColumn("age")] public int Age { get { Reads++; return 7; } }
}

public readonly record struct StructArguments(int Value);
public sealed record ClosedArguments<T>(T Value);
public sealed class Unregistered { }
public sealed class FailingParameter
{
    [DbIgnore] public int LaterReads { get; private set; }
    public int First => throw new FormatException();
    public int Later { get { LaterReads++; return 7; } }
}
