using System.Data;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class ScalarTests
{
    internal static async Task Run(MySqlConnection connection, MySqlServices services)
    {
        await using var cmd = connection.CreateCommand();
        Reject("KORM-MAP-002", () => services.ValidateResult(new(0,"required",SqlTypes.NullableText.Descriptor),
            new(0,"required",typeof(string),false)));
        var amount = SqlTypes.Define<decimal>(new(new("decimal"),typeof(decimal),SqlNullability.NonNull,new(Precision:5,Scale:2)));
        var decimalUse = Use(amount, "amount");
        services.ValidateValue(amount,999.99m,decimalUse);
        Reject("KORM-BIND-005",() => services.ValidateValue(amount,1000m,decimalUse));
        Reject("KORM-BIND-005",() => services.ValidateValue(amount,1.001m,decimalUse));
        Reject("KORM-BIND-005",() => services.ValidateValue(SqlTypes.Timestamp,new DateTime(2030,1,1,0,0,0,DateTimeKind.Utc),Use(SqlTypes.Timestamp,"local")));
        Reject("KORM-BIND-005",() => services.ValidateValue(SqlTypes.DayToSecond,TimeSpan.FromTicks(1),Use(SqlTypes.DayToSecond,"micros")));
        var nonUtc = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.FromHours(1));
        Reject("KORM-BIND-005", () => services.ValidateValue(SqlTypes.TimestampTz, nonUtc, Use(SqlTypes.TimestampTz, "offset")));
        var fractional = new DateTime(2030, 1, 1).AddTicks(1);
        Reject("KORM-BIND-005", () => services.ValidateValue(SqlTypes.Timestamp, fractional, Use(SqlTypes.Timestamp, "ticks")));
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            Reject("KORM-BIND-005", () => services.ValidateValue(SqlTypes.Float32, invalid, Use(SqlTypes.Float32, "single")));
        var binary = new byte[]{0,255};
        var frozen = ParameterCapture.Capture(SqlTypes.Binary,binary);
        binary[0] = 17;
        services.PrepareWriter(SqlTypes.Binary).Add(cmd,frozen,Use(SqlTypes.Binary,"frozen"));
        var interval = TimeSpan.FromTicks(-123456780);
        cmd.Parameters.Add(services.Parameters.Create(cmd,SqlTypes.DayToSecond,interval,Use(SqlTypes.DayToSecond,"elapsed")));
        cmd.CommandText = "SELECT UNCOMPRESS(COMPRESS(@frozen)), CAST(@elapsed AS SIGNED), CAST('9223372036854775807' AS SIGNED), CAST(@elapsed AS SIGNED)*-1";
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new Exception("Expected scalar test row.");
        var readMicros = services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor);
        if (!reader.GetFieldValue<byte[]>(0).SequenceEqual(new byte[]{0,255}) || readMicros(reader,1) != interval ||
            readMicros(reader,3) != -interval) throw new Exception("Binary capture or interval sign changed.");
        Reject("KORM-MAP-002", () => readMicros(reader,2));
        await reader.CloseAsync();
        cmd.CommandText = "SELECT CAST(1.0000000000000002 AS DOUBLE), CAST(1 AS SIGNED)";
        await using var inexact = await cmd.ExecuteReaderAsync();
        if (!await inexact.ReadAsync()) throw new Exception("Expected a floating point wire test row.");
        var readSingle = services.BindReader<float>(SqlTypes.Float32.Descriptor, "values.float32.exact");
        Reject("KORM-TYPE-005", () => readSingle(inexact, 0));
        Reject("KORM-MAP-002", () => services.ValidateReaderColumn(inexact, 1,
            new(1, inexact.GetName(1), SqlTypes.Float32.Descriptor, "values.float32.exact"),
            new(1, inexact.GetName(1), typeof(float), false)));
    }

    internal static async Task FloatingValues(OrmSession session)
    {
        const double nextAfterOne = 1.0000000000000002;
        var type = SqlTypes.NullableFloat64;
        var values = Sql.Values(
            Sql.Row(Sql.Value<double?>(null, type)),
            Sql.Row(Sql.Value<double?>(-double.MaxValue, type)),
            Sql.Row(Sql.Value<double?>(double.Epsilon, type)),
            Sql.Row(Sql.Literal<double?>(nextAfterOne, type)));
        var column = values.Column("c1", type);
        var rows = await Sql.Select(column).From(values).OrderBy(column.Asc()).ToListAsync(session);
        double?[] expected = [null, -double.MaxValue, double.Epsilon, nextAfterOne];
        if (!rows.SequenceEqual(expected))
            throw new InvalidOperationException($"VALUES changed Double precision or SQL NULL: {string.Join(", ", rows)}.");

        var singleType = SqlTypes.NullableFloat32;
        var nextSingle = float.BitIncrement(1f);
        var singles = Sql.Values(
            Sql.Row(Sql.Value<float?>(null, singleType)),
            Sql.Row(Sql.Value<float?>(-float.MaxValue, singleType)),
            Sql.Row(Sql.Value<float?>(float.Epsilon, singleType)),
            Sql.Row(Sql.Literal<float?>(nextSingle, singleType)),
            Sql.Row(Sql.Literal<float?>(float.MaxValue, singleType)));
        var cte = Sql.Cte("float_values", Sql.Select(singles.Column("c1", singleType).As("n")).From(singles));
        var source = cte.As("s");
        var number = source.Column("n", singleType);
        var results = await Sql.Select(number).From(source).With(cte).OrderBy(number.Asc()).ToListAsync(session);
        float?[] exact = [null, -float.MaxValue, float.Epsilon, nextSingle, float.MaxValue];
        if (!results.SequenceEqual(exact))
            throw new InvalidOperationException($"VALUES changed Single precision or SQL NULL: {string.Join(", ", results)}.");
    }

    internal static async Task SignedBitResults(OrmSession session)
    {
        var signed = Sql.Select(Sql.BitXor(Sql.Value(int.MinValue), Sql.Value(7)).As("bits"));
        if (await signed.SingleAsync(session) != (int.MinValue ^ 7) ||
            await Sql.Select(Sql.BitOr(int.MinValue, int.MaxValue)).SingleAsync(session) != -1 ||
            await Sql.Select(Sql.BitAnd(-1, int.MaxValue)).SingleAsync(session) != int.MaxValue ||
            await Sql.Select(Sql.BitNot(int.MaxValue)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitNand(int.MinValue, -1)).SingleAsync(session) != int.MaxValue ||
            await Sql.Select(Sql.BitNor(0, int.MaxValue)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitXNor(int.MinValue, int.MaxValue)).SingleAsync(session) != 0 ||
            await Sql.Select(Sql.Shr(int.MinValue, 31)).SingleAsync(session) != -1 ||
            await Sql.Select(Sql.Shl(1, 31)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitCount(-1)).SingleAsync(session) != 32 ||
            await Sql.Select(Sql.BitGet(int.MinValue, 31)).SingleAsync(session) != 1 ||
            await Sql.Select(Sql.BitSet(0, 31)).SingleAsync(session) != int.MinValue ||
            await Sql.Select(Sql.BitXorNullable((int?)null, 7)).SingleAsync(session) is not null)
            throw new InvalidOperationException("A signed bit result lost its Int32 value or SQL NULL.");

        // Only the right branch supplies rows. The outer column passes through both a
        // derived table and a CTE before the result binder sees the widened wire type.
        var empty = Sql.Select(Sql.Value(0).As("bits")).Where(Sql.Value(1).Eq(0));
        var derived = empty.UnionAll(signed).AsTable("d");
        var cte = Sql.Cte("bit_rows", Sql.Select(derived.Column("bits", SqlTypes.Int32)).From(derived));
        var source = cte.As("c");
        if (await Sql.Select(source.Column("bits", SqlTypes.Int32)).From(source).With(cte).SingleAsync(session) != (int.MinValue ^ 7))
            throw new InvalidOperationException("A projected bit result lost its checked reader across a query boundary.");
        if (await Sql.Select(Sql.BitXorNullable((int?)null, 7).Coalesce(13)).SingleAsync(session) != 13)
            throw new InvalidOperationException("A nullable bit projection did not retain its ordinary Coalesce fallback.");
    }

    internal static async Task VendorBinary(OrmSession session, DatabaseFamily family)
    {
        byte[] message = [0, 255];
        byte[] key = [1, 2, 3];
        var compressed = Sql.Select(Sql.VendorUncompressNullable(Sql.VendorCompress(message)).As("bytes"));
        var empty = Sql.Select(Sql.VendorUncompressNullable(Sql.VendorCompress(Array.Empty<byte>())).As("bytes"));
        var nil = Sql.Select(Sql.VendorCompressNullable((byte[]?)null).As("bytes"));
        var encrypted = Sql.Select(Sql.VendorAesDecryptNullable(Sql.VendorAesEncrypt(message,key),key).As("bytes"));
        if (!(await compressed.SingleAsync(session))!.SequenceEqual(message) ||
            (await empty.SingleAsync(session)) is not { Length: 0 } || await nil.SingleAsync(session) != null ||
            !(await encrypted.SingleAsync(session))!.SequenceEqual(message))
            throw new InvalidOperationException("Vendor binary projection changed its byte sequence or NULL.");
        if (family == DatabaseFamily.MariaDb)
        {
            var decoded = Sql.Select(Sql.VendorDecode(Sql.VendorEncode(message,key),key).As("bytes"));
            if (!(await decoded.SingleAsync(session)).SequenceEqual(message))
                throw new InvalidOperationException("MariaDB ENCODE/DECODE changed the input.");
        }
    }

    internal static void Reject(string code,Action check)
    {
        try { check(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new Exception("Expected " + code);
    }

    private static ParameterOccurrence Use<T>(SqlType<T> type,string name) => new(new(1),0,0,name,type.Descriptor);
}
