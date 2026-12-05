using System.Numerics;
using System.Text;
using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

internal static class ScalarCodecs
{
    internal static bool Text(MySqlDbColumn c) => c.ProviderType is MySqlDbType.String or MySqlDbType.VarChar or
        MySqlDbType.VarString or MySqlDbType.TinyText or MySqlDbType.Text or MySqlDbType.MediumText or MySqlDbType.LongText;
    internal static bool Binary(MySqlDbColumn c) => c.ProviderType is MySqlDbType.Binary or MySqlDbType.VarBinary or
        MySqlDbType.TinyBlob or MySqlDbType.Blob or MySqlDbType.MediumBlob or MySqlDbType.LongBlob;
    internal static bool DecimalWire(MySqlDbColumn c) => c.ProviderType is MySqlDbType.Decimal or MySqlDbType.NewDecimal;

    internal static ProviderCodecCatalog Build(DatabaseFamily family)
    {
        var b = new ProviderCodecCatalogBuilder();
        Add<sbyte>("int8", MySqlDbType.Byte, IntegerCodecs.Read<sbyte>, output: IntegerCodecs.IntegralOutput<sbyte>, accepts: IntegerCodecs.IntegralWire);
        Add<byte>("uint8", MySqlDbType.UByte, IntegerCodecs.Read<byte>, output: IntegerCodecs.IntegralOutput<byte>, accepts: IntegerCodecs.IntegralWire);
        Add<ushort>("uint16", MySqlDbType.UInt16, IntegerCodecs.Read<ushort>, output: IntegerCodecs.IntegralOutput<ushort>, accepts: IntegerCodecs.IntegralWire);
        Add<uint>("uint32", MySqlDbType.UInt32, IntegerCodecs.Read<uint>, output: IntegerCodecs.IntegralOutput<uint>, accepts: IntegerCodecs.IntegralWire);
        Add<BigInteger>("decimal-integer", MySqlDbType.NewDecimal, IntegerCodecs.ReadBigInteger, output: IntegerCodecs.Output,
            accepts: column => DecimalWire(column) || IntegerCodecs.IntegralWire(column),
            conversions: [family == DatabaseFamily.MySql ? "mysql.decimal-integer.exact.v1" : "mariadb.decimal-integer.exact.v1"]);
        Add("int16", MySqlDbType.Int16, (r,i) => r.GetInt16(i));
        Add("int32", MySqlDbType.Int32, (r,i) => r.GetInt32(i));
        Add("int64", MySqlDbType.Int64, (r,i) => r.GetInt64(i));
        Add("uint64", MySqlDbType.UInt64, (r,i) => r.GetUInt64(i));
        Add("float32", MySqlDbType.Float, (r,i) => r.GetFloat(i));
        Add("float64", MySqlDbType.Double, (r,i) => r.GetDouble(i), conversions: ["aggregate.floating.double"]);
        Add("boolean", MySqlDbType.Byte, (r,i) => Boolean(IntegerCodecs.Read<sbyte>(r,i)), v => (sbyte)(v ? 1 : 0),
            v => Boolean((sbyte)v));
        Add("decimal", MySqlDbType.NewDecimal, (r,i) => ExactDecimal.Parse(r.GetMySqlDecimal(i).ToString()),
            accepts: DecimalWire, conversions: ["aggregate.int-sum.decimal", "aggregate.decimal-sum.decimal", "aggregate.numeric-avg.decimal"]);
        Add("uuid", MySqlDbType.String, (r,i) => Guid.ParseExact(r.GetString(i), "D"), v => v.ToString("D"),
            v => Guid.ParseExact((string)v, "D"), c => c.ProviderType == MySqlDbType.String && c.ColumnSize == 36);
        Add("date", MySqlDbType.Date, (r,i) => r.GetDateOnly(i), output: v => DateOnly.FromDateTime((DateTime)v));
        Add("time", MySqlDbType.Time, (r,i) => r.GetTimeOnly(i), output: v => TimeOnly.FromTimeSpan((TimeSpan)v));
        Add("timestamp", MySqlDbType.DateTime, (r,i) => r.GetDateTime(i));
        Add("timestamptz", MySqlDbType.Timestamp, (r,i) => TemporalCodecs.Utc(r.GetDateTime(i)),
            v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified), v => TemporalCodecs.Utc((DateTime)v));
        Add("timestamptz", MySqlDbType.Timestamp, (r,i) => new DateTimeOffset(TemporalCodecs.Utc(r.GetDateTime(i))),
            v => v.UtcDateTime, v => new DateTimeOffset(TemporalCodecs.Utc((DateTime)v)));
        Add("timestamptz", MySqlDbType.DateTime, (r,i) => TemporalCodecs.Utc(r.GetDateTime(i)),
            accepts: c => c.ProviderType is MySqlDbType.DateTime or MySqlDbType.Timestamp,
            readOnly: "clock.utc-datetime");
        Add("timestamptz", MySqlDbType.DateTime, (r,i) => new DateTimeOffset(TemporalCodecs.Utc(r.GetDateTime(i))),
            accepts: c => c.ProviderType is MySqlDbType.DateTime or MySqlDbType.Timestamp,
            readOnly: "clock.utc-datetime");
        Add("interval-day-second", MySqlDbType.Int64, (r,i) => TimeSpan.FromTicks(checked(r.GetInt64(i) * 10)),
            v => v.Ticks / 10, v => TimeSpan.FromTicks(checked((long)v * 10)),
            conversions: [family == DatabaseFamily.MySql
                ? "mysql.interval-day-second.micros.v1"
                : "mariadb.interval-day-second.micros.v1"]);
        Func<MySqlDbColumn, bool> json = family == DatabaseFamily.MySql ? c => c.ProviderType == MySqlDbType.JSON : Text;
        Add("json", MySqlDbType.JSON, (r,i) => JsonText.Parse(r.GetString(i)), v => v.ToString(), v => JsonText.Parse((string)v), json);

        // MySQL's native JSON representation rounds large decimal coefficients. Only
        // a projection proven to serialize a JSON_QUERY result may read a text column.
        if (family == DatabaseFamily.MySql)
            Add("json", MySqlDbType.JSON, (r,i) => JsonText.Parse(r.GetString(i)),
                accepts: c => c.ProviderType == MySqlDbType.JSON || Text(c), readOnly: "mysql.json-query.text");

        Register(new ScalarCodec<string>("text", MySqlDbType.Text, Text, (r,i) => r.GetString(i), v => v, v => (string)v), "text");
        Register(new ScalarCodec<byte[]>("binary", MySqlDbType.Blob, Binary, (r,i) => r.GetFieldValue<byte[]>(i).ToArray(),
            v => v, v => ((byte[])v).ToArray()), "binary");
        // Untyped protocol integers use the smallest available signed or unsigned width for a
        // projected UInt64 parameter/literal. Keep the default BIGINT UNSIGNED column codec exact.
        Add("uint64", MySqlDbType.UInt64, IntegerCodecs.Read<ulong>, accepts: IntegerCodecs.IntegralWire,
            readOnly: "mysql.expression.uint64");
        static bool SignedCast(MySqlDbColumn column) => column.ProviderType is MySqlDbType.Int32 or MySqlDbType.Int64;
        Add("int16", MySqlDbType.Int64, (r,i) => checked((short)r.GetInt64(i)), accepts: c => c.ProviderType == MySqlDbType.Int16 || SignedCast(c), readOnly: "cast.int16.checked");
        Add("int32", MySqlDbType.Int64, (r,i) => checked((int)r.GetInt64(i)),
            accepts: SignedCast, readOnly: "cast.int32.checked");

        if (family == DatabaseFamily.MySql)
            Add("int64", MySqlDbType.UInt64, (r,i) => checked((long)r.GetUInt64(i)), readOnly: "mysql.window-rank.int64");
        if (family == DatabaseFamily.MariaDb)
        {
            Add("interval-day-second", MySqlDbType.Int64, (r,i) => TimeSpan.FromTicks(checked(r.GetInt64(i) * 10)),
                accepts: SignedCast, readOnly: "mariadb.literal.interval-micros");
            Add("int64", MySqlDbType.Int64, (r,i) => r.GetInt64(i), accepts: SignedCast, readOnly: "mariadb.signed.int64");
        }

        Add("uuid", MySqlDbType.VarChar, (r,i) => Guid.ParseExact(r.GetString(i), "D"),
            accepts: column => column.ProviderType is MySqlDbType.VarChar or MySqlDbType.VarString && column.ColumnSize == 36,
            readOnly: "values.uuid.canonical");
        Add("float32", MySqlDbType.Double, (r,i) => ExactSingle(r.GetDouble(i)), readOnly: "values.float32.exact");

        var strictUtf8 = new UTF8Encoding(false, true);
        foreach (var id in family == DatabaseFamily.MySql ? new[]{"json"} : new[]{"json", "text"})
            b.AddRead<ReadOnlyMemory<byte>>(new(id), "nested.payload.utf8", new ScalarCodec<ReadOnlyMemory<byte>>(id,
                MySqlDbType.JSON, json, (r,i) => strictUtf8.GetBytes(r.GetString(i)), v => v, v => (byte[])v));
        return b.Build();

        void Register<T>(ScalarCodec<T> codec, string id, string? readOnly = null, string[]? conversions = null)
        {
            if (readOnly is null) b.AddWrite(new(id), codec);
            b.AddRead(new(id), readOnly, codec);
            if (conversions is not null) foreach (var conversion in conversions) b.AddRead(new(id), conversion, codec);
        }

        void Add<T>(string id, MySqlDbType native, Func<MySqlDataReader,int,T> read,
            Func<T,object?>? encode = null, Func<object,T>? output = null, Func<MySqlDbColumn,bool>? accepts = null,
            string? readOnly = null, string[]? conversions = null) where T : struct
        {
            encode ??= v => v;
            output ??= v => (T)v;
            accepts ??= c => c.ProviderType == native;
            Register(new ScalarCodec<T>(id,native,accepts,read,encode,output), id, readOnly, conversions);
            Register(new ScalarCodec<T?>(id,native,accepts,(r,i) => read(r,i),v => encode(v!.Value),v => output(v)),
                id, readOnly, conversions);
        }
    }

    private static float ExactSingle(double value)
    {
        float single = (float)value;
        return float.IsFinite(single) && (double)single == value ? single :
            throw new OverflowException("The DOUBLE wire value is not an exact finite binary32 value.");
    }

    private static bool Boolean(sbyte value) => value switch { 0 => false, 1 => true, _ => throw new OverflowException("Expected 0 or 1.") };
}
