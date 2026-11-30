using Korda.Orm.Execution;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private readonly ProviderCodecCatalogBuilder builder = new();
    internal static ProviderCodecCatalog Build() => new ScalarCodecs().RegisterAll();

    private ProviderCodecCatalog RegisterAll()
    {
        Identity<short>("int16", NpgsqlDbType.Smallint, "int2", "cast.int16.checked");
        Identity<int>("int32", NpgsqlDbType.Integer, "int4", "cast.int32.checked");
        Identity<long>("int64", NpgsqlDbType.Bigint, "int8");
        Identity<bool>("boolean", NpgsqlDbType.Boolean, "bool");
        Identity<float>("float32", NpgsqlDbType.Real, "float4");
        Identity<double>("float64", NpgsqlDbType.Double, "float8", "aggregate.floating.double");
        Identity<decimal>("decimal", NpgsqlDbType.Numeric, "numeric", "aggregate.numeric-avg.decimal", "aggregate.decimal-sum.decimal");
        Identity<Guid>("uuid", NpgsqlDbType.Uuid, "uuid");
        Add<string, string>("text", NpgsqlDbType.Text, ["text", "varchar", "bpchar"], v => v, v => v);
        Add<byte[], byte[]>("binary", NpgsqlDbType.Bytea, ["bytea"], v => v, v => v.AsSpan().ToArray());
        builder.AddRead<decimal?>(new("decimal"), "aggregate.int-sum.decimal", new PgCodec<decimal?, decimal?>(
            "decimal", NpgsqlDbType.Numeric, ["numeric", "int8"], v => v, v => v,
            read: (reader, ordinal) => ((Npgsql.NpgsqlDataReader)reader).GetPostgresType(ordinal).InternalName == "int8"
                ? reader.GetInt64(ordinal) : reader.GetDecimal(ordinal)));
        Value<SqlTupleId, NpgsqlTid>("postgresql.tid", NpgsqlDbType.Tid, "tid",
            v => new(v.BlockNumber, v.OffsetNumber), v => new(v.BlockNumber, v.OffsetNumber), "postgresql.tid.exact.v1");
        RegisterJson();
        RegisterTemporal();
        RegisterArrays();
        RegisterRanges();
        return builder.Build();
    }

    private void Add<T, TStore>(string id, NpgsqlDbType store, string[] wires, Func<T, TStore> encode, Func<TStore, T> decode,
        string[]? aliases = null, SqlTypeId? element = null)
    {
        var codec = new PgCodec<T, TStore>(id, store, wires, encode, decode, element);
        builder.AddWrite<T>(new(id), codec).AddRead<T>(new(id), null, codec);
        foreach (var alias in aliases ?? []) builder.AddRead<T>(new(id), alias, codec);
    }
    private void Identity<T>(string id, NpgsqlDbType store, string wire, params string[] aliases) where T : struct =>
        Value<T, T>(id, store, wire, v => v, v => v, aliases);
    private void Value<T, TStore>(string id, NpgsqlDbType store, string wire, Func<T, TStore> encode, Func<TStore, T> decode,
        params string[] aliases) where T : struct where TStore : struct
    {
        Add(id, store, [wire], encode, decode, aliases);
        Add<T?, TStore?>(id, store, [wire], v => encode(v!.Value), v => decode(v!.Value), aliases);
    }
}
