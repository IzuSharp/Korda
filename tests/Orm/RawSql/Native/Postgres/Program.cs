using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Expected Native AOT.");
var endpoint = Environment.GetEnvironmentVariable("KORDA_TEST_POSTGRES") ?? throw new ArgumentException("Missing fixture endpoint.");
var builder = new NpgsqlSlimDataSourceBuilder(endpoint);
builder.EnableArrays().EnableKordaOffsetTime();
await using var source = builder.Build();
await using var session = await PostgreSqlSession.OpenAsync(source);
var text = await session.QuerySingleAsync<string>("SELECT @word::text || '@age' /* @missing */", new { word = "raw" });
if (text != "raw@age") throw new InvalidDataException();
var array = AdvancedTypeCatalog.Array(SqlTypes.NullableInt32);
foreach (int?[] values in new int?[][] { [3, null, 5], [] })
{
    var argsBag = RawParameters.Empty.WithPosition(1, array.Type, SqlArray<int?>.Create(array.Element, values));
    if (session.QuerySingle<bool>("SELECT 3 = ANY($1)", argsBag) != (values.Length != 0))
        throw new InvalidDataException("Array parameter lost its shape.");
    bool? all = session.QuerySingle<bool?>("SELECT 9 <> ALL($1)", argsBag);
    if (all != (values.Length == 0 ? true : (bool?)null)) throw new InvalidDataException("ALL lost SQL NULL semantics.");
}
var missingArray = RawParameters.Empty.WithPosition(1, SqlTypes.Nullable(array.Type), null);
if (session.QuerySingle<bool?>("SELECT 3 = ANY($1)", missingArray) is not null) throw new InvalidDataException();
var literal = session.QuerySingle<string>("SELECT $literal$@ignored $1$literal$ || @suffix::text", new { suffix = "." });
if (literal != "@ignored $1.") throw new InvalidDataException("A dollar-quoted token was interpreted as a parameter.");
var document = RawParameters.Empty.With("data", AdvancedTypeCatalog.Jsonb, JsonbText.Parse("{\"n\":42}"));
if (session.QuerySingle<int>("SELECT (@data ->> 'n')::int", document) != 42) throw new InvalidDataException();

await DynamicResults.Check(session);
await ProcedureResults.Check(session);
await TemporalOutputs.Intervals(session);
await TemporalOutputs.Clocks(session);
