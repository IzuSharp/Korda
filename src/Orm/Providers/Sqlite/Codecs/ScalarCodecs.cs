using System.Data.Common;
using System.Globalization;
using System.Text;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

internal static class ScalarCodecs
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    internal static ProviderCodecCatalog Build()
    {
        var builder = new ProviderCodecCatalogBuilder();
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
            (r,i) => TimeSpan.FromTicks(checked(r.GetInt64(i) * 10)));
        Text<decimal>("decimal", v => (v == 0 ? 0 : v).ToString("G29", Invariant), s => decimal.Parse(s,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, Invariant));
        Text<Guid>("uuid", v => v.ToString("D"), s => Guid.ParseExact(s, "D"));
        Text<DateOnly>("date", v => v.ToString("yyyy-MM-dd", Invariant), s => DateOnly.ParseExact(s, "yyyy-MM-dd", Invariant));
        Text<TimeOnly>("time", v => v.ToString("HH:mm:ss.ffffff", Invariant), s => TimeOnly.ParseExact(s, "HH:mm:ss.ffffff", Invariant));
        const string timestamp = "yyyy-MM-dd'T'HH:mm:ss.ffffff";
        Text<DateTime>("timestamp", v => v.ToString(timestamp, Invariant), s => DateTime.ParseExact(s, timestamp, Invariant));
        Text<DateTimeOffset>("timestamptz", v => v.ToString(timestamp + "'Z'", Invariant),
            s => DateTimeOffset.ParseExact(s, timestamp + "'Z'", Invariant, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
        Text<DateTime>("timestamptz", v => v.ToString(timestamp + "'Z'", Invariant),
            s => DateTime.ParseExact(s, timestamp + "'Z'", Invariant, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
        Scalar<JsonText>("json", SqliteType.Text, v => v.ToString(), (r,i) => JsonText.Parse(r.GetString(i)));
        builder.AddRead<decimal?>(new("decimal"), "aggregate.int-sum.decimal",
            new SqliteCodec<decimal?>("decimal", SqliteType.Integer, (r,i) => (decimal)r.GetInt64(i)));
        builder.AddRead<ReadOnlyMemory<byte>>(new("text"), "nested.payload.utf8",
            new SqliteCodec<ReadOnlyMemory<byte>>("text", SqliteType.Text, (r,i) => Utf8.GetBytes(r.GetString(i))));
        return builder.Build();

        void Register<T>(string id, SqliteType storage, Func<T, object> encode, Func<DbDataReader,int,T> read, string? conversion = null)
        {
            var codec = new SqliteCodec<T>(id, storage, read, encode);
            builder.AddWrite<T>(new(id), codec).AddRead<T>(new(id), null, codec);
            if (conversion is not null) builder.AddRead<T>(new(id), conversion, codec);
        }
        void Scalar<T>(string id, SqliteType storage, Func<T, object> encode, Func<DbDataReader,int,T> read,
            string? conversion = null) where T : struct
        {
            Register(id, storage, encode, read, conversion);
            Register<T?>(id, storage, v => encode(v!.Value), (r,i) => read(r,i), conversion);
        }
        void Text<T>(string id, Func<T,string> format, Func<string,T> parse) where T : struct =>
            Scalar<T>(id, SqliteType.Text, v => format(v), (r,i) =>
            {
                var text = r.GetString(i);
                var value = parse(text);
                return format(value) == text ? value : throw new FormatException();
            });
    }
}
