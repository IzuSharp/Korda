using System.Text;
using Korda.Orm.Execution;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

internal static class ScalarCodecs
{
    internal static ProviderCodecCatalog Build()
    {
        var b = new ProviderCodecCatalogBuilder();
        Identity<short>("int16", NpgsqlDbType.Smallint, "int2", "cast.int16.checked");
        Identity<int>("int32", NpgsqlDbType.Integer, "int4", "cast.int32.checked");
        Identity<long>("int64", NpgsqlDbType.Bigint, "int8");
        Identity<bool>("boolean", NpgsqlDbType.Boolean, "bool");
        Identity<float>("float32", NpgsqlDbType.Real, "float4");
        Identity<double>("float64", NpgsqlDbType.Double, "float8", "aggregate.floating.double");
        Identity<decimal>("decimal", NpgsqlDbType.Numeric, "numeric", "aggregate.numeric-avg.decimal", "aggregate.decimal-sum.decimal");
        Identity<Guid>("uuid", NpgsqlDbType.Uuid, "uuid");
        Identity<DateOnly>("date", NpgsqlDbType.Date, "date");
        Identity<TimeOnly>("time", NpgsqlDbType.Time, "time");
        Identity<DateTime>("timestamp", NpgsqlDbType.Timestamp, "timestamp");
        Identity<DateTime>("timestamptz", NpgsqlDbType.TimestampTz, "timestamptz");
        Identity<DateTimeOffset>("timestamptz", NpgsqlDbType.TimestampTz, "timestamptz");
        Identity<SqlOffsetTime>("timetz", NpgsqlDbType.TimeTz, "timetz", "postgresql.timetz.exact.v1");
        Add<string, string>("text", NpgsqlDbType.Text, ["text", "varchar", "bpchar"], v => v, v => v);
        Add<byte[], byte[]>("binary", NpgsqlDbType.Bytea, ["bytea"], v => v, v => v.AsSpan().ToArray());
        Add<JsonText, string>("json", NpgsqlDbType.Json, ["json"], v => v.ToString(), JsonText.Parse);
        Add<JsonText?, string?>("json", NpgsqlDbType.Json, ["json"], v => v?.ToString(), s => JsonText.Parse(s!));
        Add<JsonbText, string>("pg.jsonb", NpgsqlDbType.Jsonb, ["jsonb"], v => v.ToString(), JsonbText.Parse);
        Add<JsonbText?, string?>("pg.jsonb", NpgsqlDbType.Jsonb, ["jsonb"], v => v?.ToString(), s => JsonbText.Parse(s!));
        var utf8 = new UTF8Encoding(false, true);
        foreach (var (id, store, wire) in new[] { ("json", NpgsqlDbType.Json, "json"), ("pg.jsonb", NpgsqlDbType.Jsonb, "jsonb") })
            b.AddRead<ReadOnlyMemory<byte>>(new(id), "nested.payload.utf8", new PgCodec<ReadOnlyMemory<byte>, string>(
                id, store, [wire], _ => throw OrmSession.Incompatible(), s => utf8.GetBytes(s)));
        b.AddRead<decimal?>(new("decimal"), "aggregate.int-sum.decimal", new PgCodec<decimal?, decimal?>(
            "decimal", NpgsqlDbType.Numeric, ["numeric", "int8"], v => v, v => v,
            read: (reader, ordinal) => ((Npgsql.NpgsqlDataReader)reader).GetPostgresType(ordinal).InternalName == "int8"
                ? reader.GetInt64(ordinal) : reader.GetDecimal(ordinal)));
        Value<SqlTupleId, NpgsqlTid>("postgresql.tid", NpgsqlDbType.Tid, "tid",
            v => new(v.BlockNumber, v.OffsetNumber), v => new(v.BlockNumber, v.OffsetNumber), "postgresql.tid.exact.v1");
        Value<TimeSpan, NpgsqlInterval>("interval-day-second", NpgsqlDbType.Interval, "interval",
            v => new(0, v.Days, (v.Ticks % TimeSpan.TicksPerDay) / 10), v => v.Months != 0 ? throw new FormatException() :
                TimeSpan.FromTicks(checked(v.Days * TimeSpan.TicksPerDay + v.Time * 10)), "postgresql.interval-day-second.exact.v1");
        Array(SqlTypes.Int32, NpgsqlDbType.Integer, "_int4");
        Array(SqlTypes.NullableInt32, NpgsqlDbType.Integer, "_int4");
        Array(SqlTypes.Int64, NpgsqlDbType.Bigint, "_int8");
        Array(SqlTypes.NullableInt64, NpgsqlDbType.Bigint, "_int8");
        Array(SqlTypes.NullableText, NpgsqlDbType.Text, "_text");
        Range<int>(AdvancedTypeCatalog.Int4Range.Type.Descriptor.Id.Value, NpgsqlDbType.IntegerRange, "int4range", SqlTypes.Int32.Descriptor.Id);
        Range<long>(AdvancedTypeCatalog.Int8Range.Type.Descriptor.Id.Value, NpgsqlDbType.BigIntRange, "int8range", SqlTypes.Int64.Descriptor.Id);
        return b.Build();

        void Add<T, TStore>(string id, NpgsqlDbType store, string[] wires, Func<T, TStore> encode, Func<TStore, T> decode,
            string[]? aliases = null, SqlTypeId? element = null)
        {
            var codec = new PgCodec<T, TStore>(id, store, wires, encode, decode, element);
            b.AddWrite<T>(new(id), codec).AddRead<T>(new(id), null, codec);
            foreach (var alias in aliases ?? []) b.AddRead<T>(new(id), alias, codec);
        }
        void Identity<T>(string id, NpgsqlDbType store, string wire, params string[] aliases) where T : struct =>
            Value<T, T>(id, store, wire, v => v, v => v, aliases);
        void Value<T, TStore>(string id, NpgsqlDbType store, string wire, Func<T, TStore> encode, Func<TStore, T> decode,
            params string[] aliases) where T : struct where TStore : struct
        {
            Add(id, store, [wire], encode, decode, aliases);
            Add<T?, TStore?>(id, store, [wire], v => encode(v!.Value), v => decode(v!.Value), aliases);
        }
        void Array<T>(SqlType<T> element, NpgsqlDbType store, string wire)
        {
            const string id = "array";
            T[] Copy(SqlArray<T> values)
            {
                if (values.ElementType.Descriptor.Id != element.Descriptor.Id) throw Diagnostics.Conflict();
                var copy = new T[values.Count];
                for (int i = 0; i < copy.Length; i++) copy[i] = values[i];
                return copy;
            }
            Add<SqlArray<T>, T[]>(id, NpgsqlDbType.Array | store, [wire], Copy, v => SqlArray<T>.Create(element, v), element: element.Descriptor.Id);
            Add<SqlArray<T>?, T[]?>(id, NpgsqlDbType.Array | store, [wire], v => Copy(v!.Value), v => SqlArray<T>.Create(element, v!), element: element.Descriptor.Id);
        }
        void Range<T>(string id, NpgsqlDbType store, string wire, SqlTypeId element) where T : struct
        {
            NpgsqlRange<T> Encode(SqlRange<T> range) => range.IsEmpty ? NpgsqlRange<T>.Empty :
                new(range.Lower.IsInfinite ? default : range.Lower.Value, range.Lower.IsInclusive, range.Lower.IsInfinite,
                    range.Upper.IsInfinite ? default : range.Upper.Value, range.Upper.IsInclusive, range.Upper.IsInfinite);
            SqlRange<T> Decode(NpgsqlRange<T> range) => range.IsEmpty ? SqlRange<T>.Empty :
                SqlRange<T>.Create(range.LowerBoundInfinite ? RangeBound<T>.Infinite : RangeBound<T>.Finite(range.LowerBound, range.LowerBoundIsInclusive),
                    range.UpperBoundInfinite ? RangeBound<T>.Infinite : RangeBound<T>.Finite(range.UpperBound, range.UpperBoundIsInclusive), Comparer<T>.Default);
            Add<SqlRange<T>, NpgsqlRange<T>>(id, store, [wire], Encode, Decode, element: element);
            Add<SqlRange<T>?, NpgsqlRange<T>?>(id, store, [wire], v => Encode(v!.Value), v => Decode(v!.Value), element: element);
        }
    }
}
