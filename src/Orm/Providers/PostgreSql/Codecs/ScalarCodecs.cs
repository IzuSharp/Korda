using System.Data.Common;
using Korda.Orm.Execution;
using Npgsql;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal sealed partial class ScalarCodecs
{
    private readonly ProviderCodecCatalogBuilder builder = new();
    internal static ProviderCodecCatalog Build() => new ScalarCodecs().RegisterAll();

    private ProviderCodecCatalog RegisterAll()
    {
        RegisterIntegerValues();
        Identity<short>("int16", NpgsqlDbType.Smallint, "int2", "cast.int16.checked");
        Identity<int>("int32", NpgsqlDbType.Integer, "int4", "cast.int32.checked");
        Identity<long>("int64", NpgsqlDbType.Bigint, "int8");
        Identity<bool>("boolean", NpgsqlDbType.Boolean, "bool");
        Identity<float>("float32", NpgsqlDbType.Real, "float4");
        Identity<double>("float64", NpgsqlDbType.Double, "float8");
        const string floatingAggregate = "aggregate.floating.double";
        builder.AddRead<double>(new("float64"), floatingAggregate, new PgCodec<double, double>(
            "float64", NpgsqlDbType.Double, ["float4", "float8"], v => v, v => v, read: ReadFloatingAggregate));
        builder.AddRead<double?>(new("float64"), floatingAggregate, new PgCodec<double?, double?>(
            "float64", NpgsqlDbType.Double, ["float4", "float8"], v => v, v => v, read: (reader, i) => ReadFloatingAggregate(reader, i)));
        Identity<decimal>("decimal", NpgsqlDbType.Numeric, "numeric", "aggregate.numeric-avg.decimal", "aggregate.decimal-sum.decimal");
        Identity<Guid>("uuid", NpgsqlDbType.Uuid, "uuid");
        Add<SqlXml, string>("xml", NpgsqlDbType.Xml, ["xml"], value => value.Data, SqlXml.ValueOf);
        Add<string, string>("text", NpgsqlDbType.Text, ["text", "varchar", "bpchar"], v => v, v => v);
        Add<byte[], byte[]>("binary", NpgsqlDbType.Bytea, ["bytea"], v => v, v => v.AsSpan().ToArray());
        builder.AddRead<decimal?>(new("decimal"), "aggregate.int-sum.decimal", new PgCodec<decimal?, decimal?>(
            "decimal", NpgsqlDbType.Numeric, ["numeric", "int8"], v => v, v => v,
            read: (reader, ordinal) => ((Npgsql.NpgsqlDataReader)reader).GetPostgresType(ordinal).InternalName == "int8"
                ? reader.GetInt64(ordinal) : reader.GetDecimal(ordinal)));
        Add<SqlTupleId, NpgsqlTid>("postgresql.tid", NpgsqlDbType.Tid, ["tid"],
            v => new(v.BlockNumber, v.OffsetNumber), v => new(v.BlockNumber, v.OffsetNumber),
            ["postgresql.tid.exact.v1"], read: ReadTupleId);
        Add<SqlTupleId?, NpgsqlTid?>("postgresql.tid", NpgsqlDbType.Tid, ["tid"],
            v => new(v!.Value.BlockNumber, v.Value.OffsetNumber), v => new(v!.Value.BlockNumber, v.Value.OffsetNumber),
            ["postgresql.tid.exact.v1"], read: (reader, ordinal) => ReadTupleId(reader, ordinal));
        Value<SqlInet, NpgsqlInet>(AdvancedTypeCatalog.Inet.Type.Descriptor.Id.Value, NpgsqlDbType.Inet, "inet",
            v => new NpgsqlInet(v.Address, v.PrefixLength), v => new SqlInet(v.Address, v.Netmask), AdvancedTypeCatalog.Inet.CodecId);
        Identity<System.Net.IPNetwork>(AdvancedTypeCatalog.Cidr.Type.Descriptor.Id.Value, NpgsqlDbType.Cidr, "cidr",
            AdvancedTypeCatalog.Cidr.CodecId);
        RegisterExtensions();
        RegisterJson();
        RegisterTemporal();
        RegisterArrays();
        RegisterRanges();
        return builder.Build();
    }

    // PostgreSQL preserves real for SUM(real), while AVG(real) and SUM(double precision) return float8.
    private static double ReadFloatingAggregate(DbDataReader reader, int ordinal) =>
        ((Npgsql.NpgsqlDataReader)reader).GetPostgresType(ordinal).InternalName == "float4"
            ? reader.GetFloat(ordinal) : reader.GetDouble(ordinal);

    // NpgsqlDataReader.GetBytes with no destination returns the original field length
    // without consuming its payload. The pinned NpgsqlTid reader owns network-order decoding.
    internal static NpgsqlTid ReadTupleId(DbDataReader reader, int ordinal)
    {
        if (reader.GetBytes(ordinal, 0, null, 0, 0) != 6)
            throw new FormatException("Expected a six-byte PostgreSQL tid.");
        return reader.GetFieldValue<NpgsqlTid>(ordinal);
    }

    private void Add<T, TStore>(string id, NpgsqlDbType store, string[] wires, Func<T, TStore> encode, Func<TStore, T> decode,
        string[]? aliases = null, SqlTypeId? element = null, Func<DbDataReader, int, TStore>? read = null,
        Func<NpgsqlParameter>? createOutput = null, string wireSchema = "pg_catalog", Action<T>? validateInput = null)
    {
        var codec = new PgCodec<T, TStore>(id, store, wires, encode, decode, element, read, createOutput, wireSchema, validateInput: validateInput);
        builder.AddWrite<T>(new(id), codec).AddRead<T>(new(id), null, codec);
        foreach (var alias in aliases ?? []) builder.AddRead<T>(new(id), alias, codec);
    }
    private void Identity<T>(string id, NpgsqlDbType store, string wire, params string[] aliases) where T : struct =>
        Value<T, T>(id, store, wire, v => v, v => v, aliases);
    private void Value<T, TStore>(string id, NpgsqlDbType store, string wire, Func<T, TStore> encode, Func<TStore, T> decode,
        params string[] aliases) where T : struct where TStore : struct
    {
        static NpgsqlParameter CreateOutput() => new NpgsqlParameter<TStore?>();
        Add(id, store, [wire], encode, decode, aliases, createOutput: CreateOutput);
        Add<T?, TStore?>(id, store, [wire], v => encode(v!.Value), v => decode(v!.Value), aliases, createOutput: CreateOutput);
    }
}
