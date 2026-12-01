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
    }

    internal static async Task NullableTextFunctions(OrmSession session)
    {
        foreach (var (input, expected) in new (string?, string?)[] { ("abçx", "b界"), (null, null), ("", "") })
        {
            var replace = Sql.ReplaceNullable(Sql.Value<string?>(input), "ç", "界");
            if (await Sql.Select(Sql.SubstringNullable(replace, 2, 2)).SingleAsync(session) != expected)
                throw new Exception("SUBSTRING of REPLACE lost its nullable character result.");
        }
        if (await Sql.Select(Sql.SubstringNullable(Sql.Literal<string?>(null), 1, 1)).SingleAsync(session) is not null)
            throw new Exception("SUBSTRING of a typed NULL text literal returned a value.");
    }

    internal static async Task ScalarMeasures(OrmSession session, SqlProfile profile)
    {
        foreach (bool missing in new[] { false, true })
        {
            byte[]? bytes = missing ? null : [0, 255, 32];
            string? text = missing ? null : "abç";
            (Field<int?> Field, int Expected)[] cases =
            [
                (Sql.AsciiNullable(text), 97), (Sql.SignNullable(missing ? null : (double?)-1.5), -1),
                (Sql.CharLengthNullable(text), 3), (Sql.OctetLengthNullable(text), 4), (Sql.BitLengthNullable(text), 32),
                (Sql.PositionNullable(text, "ç"), 3), (Sql.BinaryLengthNullable(bytes), 3),
                (Sql.BinaryOctetLengthNullable(Sql.BinarySubstringNullable(bytes, 1, 2)), 2),
                (Sql.BinaryBitLengthNullable(bytes), 24), (Sql.BinaryPositionNullable(bytes, new byte[] { 255 }), 2),
                (Sql.VendorUncompressedLengthNullable(Sql.VendorCompressNullable(bytes)), 3)
            ];
            foreach (var (field, expected) in cases)
            {
                var query = Sql.Select(field);
                if (SqlRenderer.Render(query, profile).Result.Columns[0].ConversionId != "cast.int32.checked" ||
                    await query.SingleAsync(session) != (missing ? (int?)null : expected))
                    throw new Exception("The signed scalar measurement lost its declared Int32 or SQL NULL.");
            }
        }
    }

    internal static async Task WidthBuckets(OrmSession session)
    {
        foreach (var (value, expected) in new (double?, int?)[] { (-1, 0), (9, 3), (16, 5), (null, null) })
        {
            var field = Sql.WidthBucketNullable(value, 0, 16, 4).As("bucket");
            if (await Sql.Select(field).SingleAsync(session) != expected)
                throw new Exception("WIDTH_BUCKET returned the wrong nullable Int32 bucket.");
        }
        try
        {
            await Sql.Select(Sql.WidthBucket(16, 0, 16, int.MaxValue)).SingleAsync(session);
            throw new Exception("A bucket above Int32.MaxValue was accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-005") { }
    }

    internal static async Task FloatingFunctions(OrmSession session)
    {
        double adjacent = Math.BitIncrement(1d);
        (Field<double> Field, double Expected)[] cases = [
            (Sql.Abs(Sql.Value(-adjacent)), adjacent),
            (Sql.Ceil(-12.25), -12d), (Sql.Floor(-12.25), -13d),
            (Sql.Minus(-adjacent), adjacent), (Sql.Neg(adjacent), -adjacent),
            (Sql.Round(-12.25), -12d), (Sql.Round(-12.375, 2), -12.38),
            (Sql.Trunc(-12.25), -12d), (Sql.Trunc(-12.375, 2), -12.37)
        ];
        foreach (var (field, expected) in cases)
        {
            double actual = await Sql.Select(field).SingleAsync(session);
            if (actual != expected)
                throw new InvalidOperationException($"Float64 scalar returned {actual:R}, expected {expected:R}.");
        }
        if (await Sql.Select(Sql.AbsNullable((double?)null)).SingleAsync(session) is not null)
            throw new InvalidOperationException("ABS must preserve typed NULL.");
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
