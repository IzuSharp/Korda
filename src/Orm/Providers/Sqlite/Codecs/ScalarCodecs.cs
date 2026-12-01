using System.Data.Common;
using System.Numerics;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

internal sealed partial class ScalarCodecs
{
    private readonly ProviderCodecCatalogBuilder builder = new();
    internal static ProviderCodecCatalog Build() => new ScalarCodecs().RegisterAll();

    private ProviderCodecCatalog RegisterAll()
    {
        Scalar<sbyte>("int8", SqliteType.Integer, v => (long)v, (r,i) => checked((sbyte)r.GetInt64(i)));
        Scalar<byte>("uint8", SqliteType.Integer, v => (long)v, (r,i) => checked((byte)r.GetInt64(i)));
        Scalar<ushort>("uint16", SqliteType.Integer, v => (long)v, (r,i) => checked((ushort)r.GetInt64(i)));
        Scalar<uint>("uint32", SqliteType.Integer, v => (long)v, (r,i) => checked((uint)r.GetInt64(i)));
        Scalar<BigInteger>("decimal-integer", SqliteType.Integer, v => (long)v, (r,i) => new BigInteger(r.GetInt64(i)));
        Scalar<short>("int16", SqliteType.Integer, v => (long)v, (r,i) => checked((short)r.GetInt64(i)), "cast.int16.checked");
        Scalar<int>("int32", SqliteType.Integer, v => (long)v, (r,i) => checked((int)r.GetInt64(i)), "cast.int32.checked");
        Scalar<long>("int64", SqliteType.Integer, v => v, (r,i) => r.GetInt64(i));
        Scalar<bool>("boolean", SqliteType.Integer, v => v ? 1L : 0L,
            (r,i) => r.GetInt64(i) switch { 0 => false, 1 => true, _ => throw new FormatException() });
        Scalar<double>("float64", SqliteType.Real, v => v, (r,i) => r.GetDouble(i), "aggregate.floating.double");
        Scalar<float>("float32", SqliteType.Real, v => (double)v, (r,i) =>
        {
            var value = r.GetDouble(i);
            float result = (float)value;
            return (double)result == value ? result : throw new OverflowException();
        });
        Register("text", SqliteType.Text, (string v) => v, (r,i) => r.GetString(i));
        Register("binary", SqliteType.Blob, (byte[] v) => v, (r,i) => r.GetFieldValue<byte[]>(i).AsSpan().ToArray());
        Scalar<TimeSpan>("interval-day-second", SqliteType.Integer, v => v.Ticks / 10,
            (r,i) => TimeSpan.FromTicks(checked(r.GetInt64(i) * 10)), "sqlite.interval-day-second.micros.v1");
        builder.AddRead<decimal?>(new("decimal"), "aggregate.int-sum.decimal",
            new SqliteCodec<decimal?>("decimal", SqliteType.Integer, (r,i) => (decimal)r.GetInt64(i)));
        RegisterTextValues();
        RegisterJson();
        return builder.Build();
    }

    private void Register<T>(string id, SqliteType storage, Func<T, object> encode, Func<DbDataReader,int,T> read, string? conversion = null)
    {
        var codec = new SqliteCodec<T>(id, storage, read, encode);
        builder.AddWrite<T>(new(id), codec).AddRead<T>(new(id), null, codec);
        if (conversion is not null) builder.AddRead<T>(new(id), conversion, codec);
    }
    private void Scalar<T>(string id, SqliteType storage, Func<T, object> encode, Func<DbDataReader,int,T> read,
        string? conversion = null) where T : struct
    {
        Register(id, storage, encode, read, conversion);
        Register<T?>(id, storage, v => encode(v!.Value), (r,i) => read(r,i), conversion);
    }
}
