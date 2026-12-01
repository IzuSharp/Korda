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

    internal static async Task NullParameterResults(OrmSession session, MySqlConnection db, MySqlServices services)
    {
        foreach (string? value in new string?[] { "chosen", null })
        {
            string? result = await Sql.Select(Sql.Value<string>(value!)).SingleAsync(session);
            if (value != result) throw new InvalidOperationException("A nullable text projection changed on the wire.");
        }
        if (await Sql.Select(Sql.Value<int?>(null, SqlTypes.NullableInt32)).SingleAsync(session) is not null)
            throw new InvalidOperationException("A nullable Int32 projection changed SQL NULL.");

        await using var command = db.CreateCommand();
        command.CommandText = "SELECT NULL AS required, CAST(NULL AS BINARY) AS wrong_type";
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("The NULL wire fixture has no row.");
        services.ValidateReaderColumn(reader, 0, new(0, "required", SqlTypes.Text.Descriptor), new(0, "required", typeof(string), false));
        Reject("KORM-MAP-003", () => services.BindReader<string>(SqlTypes.Text.Descriptor)(reader, 0));
        Reject("KORM-MAP-002", () => services.ValidateReaderColumn(reader, 1,
            new(1, "wrong_type", SqlTypes.NullableText.Descriptor), new(1, "wrong_type", typeof(string), true)));
    }

    internal static async Task SignedIntegerLiterals(OrmSession session, SqlProfile profile)
    {
        var ordered = Sql.Select(Sql.One()).OrderBy(Sql.Value(2).Desc().NullsLast());
        if (await ordered.SingleAsync(session) != 1)
            throw new InvalidOperationException("A bound integer sort key changed the selected column.");

        foreach (long value in new long[] { -53, 53, (long)int.MaxValue + 1, long.MinValue, long.MaxValue })
        {
            var query = Sql.Select(Sql.Value(value, SqlTypes.Int64));
            var conversion = SqlRenderer.Render(query, profile).Result.Columns[0].ConversionId;
            if (conversion != (profile.Family == DatabaseFamily.MariaDb ? "mariadb.signed.int64" : null) ||
                await query.SingleAsync(session) != value)
                throw new InvalidOperationException("An Int64 result parameter changed its value or its profile reader.");
        }
        if (await Sql.Select(Sql.Value<long?>(null, SqlTypes.NullableInt64)).SingleAsync(session) is not null)
            throw new InvalidOperationException("A projected nullable Int64 parameter lost SQL NULL.");

        foreach (int value in new[] { 2, int.MinValue, int.MaxValue })
        {
            if (await Sql.Select(Sql.Value(value, SqlTypes.Int32)).SingleAsync(session) != value)
                throw new InvalidOperationException("A projected Int32 parameter lost its signed value.");
        }
        foreach (short value in new short[] { 2, short.MinValue, short.MaxValue })
        {
            var input = Sql.Select(Sql.Value(value, SqlTypes.Int16).As("value")).AsTable("signed_input");
            if (await Sql.Select(input.Column("value", SqlTypes.Int16)).From(input).SingleAsync(session) != value)
                throw new InvalidOperationException("A derived Int16 parameter lost its signed value.");
        }
        foreach (int value in new[] { 1, -1, int.MaxValue, int.MinValue })
        {
            var query = Sql.Select(Sql.Literal(value, SqlTypes.Int32).As("number"));
            if (await query.SingleAsync(session) != value)
                throw new InvalidOperationException("An Int32 SQL literal changed on the wire.");
        }
        foreach (short value in new short[] { 4, short.MinValue, short.MaxValue })
        {
            var projection = Sql.SelectDynamic(Sql.Literal(3).As("first"), Sql.Literal(value).As("second"));
            var record = await projection.SingleAsync(session);
            if (record.Get(0, SqlTypes.Int32) != 3 || record.Get(1, SqlTypes.Int16) != value)
                throw new InvalidOperationException("A signed literal in a dynamic projection changed type or value.");
        }
        var narrowSource = Sql.Select(Sql.Literal((short)4).As("number")).AsTable("int16_literal");
        var narrowDerived = Sql.Select(narrowSource.Column("number", SqlTypes.Int16)).From(narrowSource);
        if (await narrowDerived.SingleAsync(session) != (short)4)
            throw new InvalidOperationException("A derived Int16 literal lost its checked result reader.");
        var source = Sql.Select(Sql.One().As("number")).AsTable("literal_value");
        var derived = Sql.Select(source.Column("number", SqlTypes.Int32)).From(source);
        if (await derived.SingleAsync(session) != 1)
            throw new InvalidOperationException("An aliased derived literal lost its result reader.");

        var table = Table.Define(new(["physical_column"]));
        var ordinary = Sql.Select(table.Column("number", SqlTypes.Int32)).From(table);
        if (SqlRenderer.Render(ordinary, profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("An ordinary Int32 column acquired a literal conversion.");
    }

    internal static void PhysicalIntegerColumns(OrmSession session)
    {
        var table = Table.Define(new(["korda_driver_parent"]));
        var valid = Sql.SelectDynamic(table.Column("a", SqlTypes.Int32), table.Column("b", SqlTypes.Int16)).From(table).Single(session);
        if (valid.Get(0, SqlTypes.Int32) != 1 || valid.Get(1, SqlTypes.Int16) != 1)
            throw new InvalidOperationException("A physical signed column changed type or value.");
        var wrong = Sql.SelectDynamic(table.Column("a", SqlTypes.Int16)).From(table);
        Reject("KORM-MAP-002", () => wrong.Single(session));
        var wrongWide = Sql.Select(table.Column("a", SqlTypes.Int64)).From(table);
        Reject("KORM-MAP-002", () => wrongWide.Single(session));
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
