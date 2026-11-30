using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;
using System.Runtime.CompilerServices;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native execution required.");

// The unannotated record is discovered from the exact Fluent projection symbol.
_ = Sql.Project<RecordCtor>(Sql.Value(1L, SqlTypes.Int64).As("Id"));
GenericProjection.Forward<GenericDto>();
var services = new MappingServices();
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
var viaHelper = Read(Mapping<Envelope<GenericDto>>.Get().BindRaw(services), "SELECT 22 AS Id");
Require(viaHelper.Id == 22, "Transitive source-local generic projection demand");
var row = Mapping<RecordCtor>.Get();
var shape = ResultShape.Flat([
    new(0, "Score", SqlTypes.NullableInt64.Descriptor),
    new(1, "Id", SqlTypes.Int64.Descriptor),
    new(2, "Name", SqlTypes.Text.Descriptor)]);
var factory = row.Bind(shape, services);
var actual = Read(factory, "SELECT NULL AS Score, 7 AS Id, 'Sam' AS Name");
Require(actual == new RecordCtor(7, "Sam", null), "Record constructor and SQL NULL");
Expect("KORM-MAP-002", () => Read(factory, "SELECT 7 AS Id, NULL AS Score, 'Sam' AS Name"));
var raw = Read(row.BindRaw(services), "SELECT 'Ada' AS NAME, 42 AS score, 3 AS ID");
Require(raw == new RecordCtor(3, "Ada", 42), "Raw reordered case-insensitive names");
Expect("KORM-MAP-002", () => Read(row.BindRaw(services), "SELECT 1 AS Id, 2 AS ID, 3 AS Name"));

var mapped = Mapping<InitClass>.Get();
var match = ResultShape.Flat([new(0, "column_alias", SqlTypes.Int64.Descriptor, "fixture.identity.int64")]);
services.BindIds.Clear();
Require(Read(mapped.Bind(match, services), "SELECT 19 AS column_alias").Id == 19 &&
    services.BindIds.SequenceEqual(["fixture.identity.int64"]) && services.IdentityReads == 1, "One effective read conversion");
services.BindIds.Clear();
var memberOnly = ResultShape.Flat([new(0, "column_alias", SqlTypes.Int64.Descriptor)]);
Require(Read(mapped.Bind(memberOnly, services), "SELECT 21 AS column_alias").Id == 21 &&
    services.BindIds.SequenceEqual(["fixture.identity.int64"]) && services.IdentityReads == 2, "Member-only read conversion");
services.BindIds.Clear();
var conflict = ResultShape.Flat([new(0, "column_alias", SqlTypes.Int64.Descriptor, "fixture.other")]);
Expect("KORM-MAP-002", () => mapped.Bind(conflict, services));
Require(services.BindIds.Count == 0, "Conflict must precede any codec binding");

var castShape = ResultShape.Flat([new(0, "Medium", SqlTypes.Int32.Descriptor, "cast.int32.checked"),
    new(1, "Small", SqlTypes.Int16.Descriptor, "cast.int16.checked")]);
var cast = Read(Mapping<CastValues>.Get().Bind(castShape, services), "SELECT 456 AS Medium, 123 AS Small");
Require(cast == new CastValues(123, 456) &&
    services.BindIds.Order().SequenceEqual(new[] { "cast.int16.checked", "cast.int32.checked" }), "Projection-only conversions");
Require(Read(Mapping<Container<int>.Inner>.Get().BindRaw(services), "SELECT 32 AS Value").Value == 32 &&
    Read(Mapping<Container<long>.Inner>.Get().BindRaw(services), "SELECT 64 AS Value").Value == 64,
    "Distinct closures of a generic declaring type");
services.BindIds.Clear();
var aggregate = ResultShape.Flat([new(0, "Total", SqlTypes.NullableDecimal.Descriptor, "aggregate.int-sum.decimal")]);
var totalFactory = Mapping<AggregateTotal>.Get().Bind(aggregate, services);
Require(Read(totalFactory, "SELECT SUM(x) AS Total FROM (SELECT NULL AS x)").Total is null &&
    Read(totalFactory, "SELECT SUM(x) AS Total FROM (SELECT 42 AS x)").Total == 42m &&
    services.BindIds.SequenceEqual(["aggregate.int-sum.decimal"]), "Integer SUM conversion and SQL NULL");
var missing = ResultShape.Flat([new(0, "Id", SqlTypes.Int64.Descriptor)]);
Expect("KORM-MAP-002", () => Mapping<MissingCodec>.Get().Bind(missing, services));
var marked = Read(Mapping<MarkedConstructor>.Get().BindRaw(services), "SELECT 33 AS Id, 'matched' AS Label");
Require(marked.Id == 33 && marked.Label == "matched", "A marked constructor wins before remaining initializer assignments");
Require(Read(Mapping<RequiredConstructor>.Get().BindRaw(services), "SELECT 88 AS Id").Id == 88,
    "Required members also receive an initializer when a constructor lacks SetsRequiredMembers");
var box = Read(Mapping<Box<long>>.Get().BindRaw(services), "SELECT 51 AS Value");
Require(box.Value == 51, "Explicit closed generic hint and required initializer");
Require(Mapping<Row<long, long?>>.Get() is not null, "Closed built-in row registration");
await MappedExecution.VerifyAsync(connection);
#if SNAPSHOTS
SnapshotChecks.Verify(connection);
#endif
Console.WriteLine("Generated DTO and closed row mappings passed under Linux Native AOT.");

T Read<T>(Dapper.RowFactory<T> factory, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    using var reader = command.ExecuteReader();
    if (!reader.Read()) throw new Exception("Fixture row is missing.");
    return factory.Read(reader);
}

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static void Expect(string code, Action action)
{
    try { action(); }
    catch (KordaOrmException e) when (e.Code == code) { return; }
    throw new Exception("Missing expected failure " + code);
}
