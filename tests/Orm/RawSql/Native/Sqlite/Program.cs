using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using RawFixture;

Require(!RuntimeFeature.IsDynamicCodeSupported);
await using var session = await SqliteSession.OpenAsync("Data Source=:memory:");
Require(Queries.Repeat(session, 3) == 6);
string sql = "SELECT '@age' AS Name, @age + @age AS Id /* @absent */";
var values = new Counting();
var result = await session.QueryAsync<Record>(sql, values);
Require(result.Single() == new Record(14, "@age") && values.Reads == 1);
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
static void Fail(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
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
