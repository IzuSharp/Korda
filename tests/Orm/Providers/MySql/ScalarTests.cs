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
        var output = Sql.Select(Sql.One().As("v")).Projection;
        var walk = Sql.RecursiveCte<int>("literal_walk", output.Shape, self => Sql.Select(Sql.One().As("v"))
            .UnionAll(Sql.Select(Sql.Two().As("v")).From(self).Where(self.Column("v", SqlTypes.Int32).Eq(Sql.One()))));
        var named = Sql.WithRecursive(walk).SelectFrom(Sql.Name("literal_walk"), output);
        if (SqlRenderer.Render(named, profile).Result.Columns[0].ConversionId != "cast.int32.checked" ||
            !(await named.ToListAsync(session)).Order().SequenceEqual([1, 2]))
            throw new InvalidOperationException("A named recursive CTE lost the integer conversion from its anchor.");
        var qualified = Sql.WithRecursive(walk).SelectFrom(Sql.Name("physical_schema", "literal_walk"), output);
        if (SqlRenderer.Render(qualified, profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("A qualified physical table inherited a CTE's result conversion.");

        var ordered = Sql.Select(Sql.One()).OrderBy(Sql.Value(2).Desc().NullsLast());
        if (await ordered.SingleAsync(session) != 1)
            throw new InvalidOperationException("A bound integer sort key changed the selected column.");

        if (await Sql.Select(Sql.CastNull<short>()).SingleAsync(session) is not null ||
            await Sql.Select(Sql.CastNull<int>()).SingleAsync(session) is not null ||
            await Sql.Select(Sql.CastNull<long>()).SingleAsync(session) is not null)
            throw new InvalidOperationException("A signed CAST of SQL NULL must keep its logical width and null value.");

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

        var guid = new Guid("967518a5-cf74-431b-a2df-1b7296bd8e74");
        var elapsed = TimeSpan.FromTicks(-12345670L);
        if (await Sql.Select(Sql.Literal(guid)).SingleAsync(session) != guid ||
            await Sql.Select(Sql.Literal(elapsed)).SingleAsync(session) != elapsed ||
            await Sql.Select(Sql.Literal((TimeSpan?)null)).SingleAsync(session) is not null ||
            await Sql.Select(Sql.Literal((JsonText?)null)).SingleAsync(session) is not null)
            throw new InvalidOperationException("A typed literal lost its value or SQL nullability on the wire.");

        var unsigned = Sql.Select(Sql.Literal((ulong?)17));
        if (await unsigned.SingleAsync(session) != 17UL ||
            await Sql.Select(Sql.Value(ulong.MaxValue)).SingleAsync(session) != ulong.MaxValue ||
            await Sql.Select(Sql.Literal((ulong?)null)).SingleAsync(session) is not null)
            throw new InvalidOperationException("A projected UInt64 lost its width or SQL nullability.");

        var table = Table.Define(new(["physical_column"]));
        if (SqlRenderer.Render(Sql.Select(table.Column("number", SqlTypes.UInt64)).From(table), profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("A physical BIGINT UNSIGNED column acquired an expression conversion.");
        var ordinary = Sql.Select(table.Column("number", SqlTypes.Int32)).From(table);
        if (SqlRenderer.Render(ordinary, profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("An ordinary Int32 column acquired a literal conversion.");
    }

    internal static async Task PromotedIntegerResults(OrmSession session, SqlProfile profile, MySqlConnection connection, MySqlServices services)
    {
        string? signed = profile.Family == DatabaseFamily.MariaDb ? "mariadb.signed.int64" : null;
        var narrow = Sql.Select(Sql.Literal(3).Cast(SqlTypes.Int64));
        var wide = Sql.Select(Sql.Literal(long.MaxValue).Cast(SqlTypes.Int64));
        var derived = Sql.Select(Sql.Literal(-7).Cast(SqlTypes.Int64).As("n")).AsTable("casts");
        var nested = Sql.Select(derived.Column("n", SqlTypes.Int64)).From(derived);
        if (SqlRenderer.Render(narrow, profile).Result.Columns[0].ConversionId != signed ||
            SqlRenderer.Render(wide, profile).Result.Columns[0].ConversionId != signed ||
            SqlRenderer.Render(nested, profile).Result.Columns[0].ConversionId != signed ||
            await narrow.SingleAsync(session) != 3L || await wide.SingleAsync(session) != long.MaxValue ||
            await nested.SingleAsync(session) != -7L)
            throw new InvalidOperationException("The signed integer literal CAST lost its value, width or derived projection origin.");
        var physical = Table.Define(Sql.Name("physical"));
        if (SqlRenderer.Render(Sql.Select(physical.Column("n", SqlTypes.Int64)).From(physical), profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("An ordinary BIGINT column acquired a signed expression conversion.");
        foreach (var (value, divisor, quotient, remainder) in new (long?, long, long?, long?)[]
            { (-17, 5, -3, -2), (long.MaxValue, 1, long.MaxValue, 0), (long.MinValue, 1, long.MinValue, 0), (null, 3, null, null) })
        {
            var quotientQuery = Sql.Select(Sql.Value(value).IntegerDivide(divisor));
            var remainderQuery = Sql.Select(Sql.Value(value).Modulo(divisor));
            string? expectedCodec = profile.Family == DatabaseFamily.MariaDb ? "mariadb.signed.int64" : null;
            if (SqlRenderer.Render(quotientQuery, profile).Result.Columns[0].ConversionId != expectedCodec ||
                await quotientQuery.SingleAsync(session) != quotient || await remainderQuery.SingleAsync(session) != remainder)
                throw new Exception("Promoted Int64 arithmetic did not retain its signed result.");
        }

        try
        {
            await Sql.Select(Sql.Value(long.MinValue).IntegerDivide(-1L)).SingleAsync(session);
            throw new InvalidOperationException("An overflowing signed integer quotient was accepted.");
        }
        catch (MySqlException error) when (error.Number == 1690) { }

        if (profile.Family == DatabaseFamily.MariaDb)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT CAST(17 AS DECIMAL(8,0)) AS total";
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) throw new Exception("Expected the decimal control row.");
            var declared = new ResultColumn(0, "total", SqlTypes.Int64.Descriptor, "mariadb.signed.int64");
            Reject("KORM-MAP-002", () => services.ValidateReaderColumn(reader, 0, declared, new(0, "total", typeof(long), false)));
        }
    }

    internal static async Task WindowIntegerResults(OrmSession session, SqlProfile profile, MySqlConnection connection, MySqlServices services)
    {
        var order = Sql.Window().OrderBy(Sql.One().Asc());
        foreach (var rank in new[] { Sql.RowNumber(), Sql.Rank(), Sql.DenseRank(), Sql.Ntile(Sql.One()) })
        {
            var query = Sql.Select(rank.Over(order));
            string? expected = profile.Family == DatabaseFamily.MySql ? "mysql.window-rank.int64" : null;
            if (SqlRenderer.Render(query, profile).Result.Columns[0].ConversionId != expected || await query.SingleAsync(session) != 1L)
                throw new InvalidOperationException("A ranking result lost its signed logical value.");
        }
        var physical = Table.Define(Sql.Name("numbers"));
        var integer = physical.Column("n", SqlTypes.Int32);
        var navigated = Sql.Select(Sql.FirstValue(integer).Over(order)).From(physical);
        if (SqlRenderer.Render(navigated, profile).Result.Columns[0].ConversionId != (profile.Family == DatabaseFamily.MySql ? "cast.int32.checked" : null) ||
            SqlRenderer.Render(Sql.Select(integer).From(physical), profile).Result.Columns[0].ConversionId is not null)
            throw new InvalidOperationException("An INTEGER column lost its distinction from the window result.");

        if (profile.Family != DatabaseFamily.MySql) return;
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TEMPORARY TABLE grouping_flags_test(k INTEGER NOT NULL)";
        await command.ExecuteNonQueryAsync();
        command.CommandText = "INSERT INTO grouping_flags_test VALUES (1), (1), (2)";
        await command.ExecuteNonQueryAsync();
        var groups = Table.Define(Sql.Name("grouping_flags_test"));
        var key = groups.Column("k", SqlTypes.Int32);
        var indicator = Sql.Select(Sql.Grouping(key)).From(groups).GroupBy(Sql.Rollup(key));
        if (SqlRenderer.Render(indicator, profile).Result.Columns[0].ConversionId != "cast.int32.checked" ||
            !(await indicator.ToListAsync(session)).Order().SequenceEqual([0, 0, 1]))
            throw new InvalidOperationException("MySQL GROUPING lost a group or subtotal mask.");
        command.CommandText = "SELECT CAST(18446744073709551615 AS UNSIGNED) AS oversized, CAST(-1 AS SIGNED) AS signed_value";
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("Missing rank width controls.");
        var read = services.BindReader<long>(SqlTypes.Int64.Descriptor, "mysql.window-rank.int64");
        var oversized = new ResultColumn(0, "oversized", SqlTypes.Int64.Descriptor, "mysql.window-rank.int64");
        var signed = new ResultColumn(1, "signed_value", SqlTypes.Int64.Descriptor, "mysql.window-rank.int64");
        services.ValidateReaderColumn(reader, 0, oversized, new(0, "oversized", typeof(long), false));
        Reject("KORM-TYPE-005", () => read(reader, 0));
        Reject("KORM-MAP-002", () => services.ValidateReaderColumn(reader, 1, signed, new(1, "signed_value", typeof(long), false)));
    }

    internal static async Task NullableTextFunctions(OrmSession session)
    {
        foreach (var (input, expected) in new (string?, string?)[] { ("abçx", "b界"), (null, null), ("", "") })
        {
            var replace = Sql.ReplaceNullable(Sql.Value<string?>(input), "ç", "界");
            if (await Sql.Select(Sql.SubstringNullable(replace, 2, 2)).SingleAsync(session) != expected)
                throw new Exception("SUBSTRING of REPLACE lost its nullable character result.");
        }
        foreach (string? source in new string?[] { "a猫c", null })
        {
            var inserted = Sql.InsertTextNullable(Sql.Value<string?>(source), 2, 1, "界");
            if (await Sql.Select(inserted).SingleAsync(session) != (source is null ? null : "a界c"))
                throw new Exception("A nullable source changed the character result or replacement position of INSERT.");
        }
        if (await Sql.Select(Sql.SubstringNullable(Sql.Literal<string?>(null), 1, 1)).SingleAsync(session) is not null)
            throw new Exception("SUBSTRING of a typed NULL text literal returned a value.");
    }

    internal static async Task TemporalScalars(OrmSession session)
    {
        foreach (DateOnly? date in new DateOnly?[] { new(2024, 2, 28), null })
        {
            TimeOnly? time = date.HasValue ? new(23, 58, 57) : null;
            if (await Sql.Select(Sql.DateAddNullable(date, 1)).SingleAsync(session) != date?.AddDays(1) ||
                await Sql.Select(Sql.LocalDateSubNullable(date, 1)).SingleAsync(session) != date?.AddDays(-1) ||
                await Sql.Select(Sql.HourNullable(time)).SingleAsync(session) != time?.Hour ||
                await Sql.Select(Sql.MinuteNullable(time)).SingleAsync(session) != time?.Minute ||
                await Sql.Select(Sql.SecondNullable(time)).SingleAsync(session) != time?.Second ||
                await Sql.Select(Sql.YearNullable(date)).SingleAsync(session) != date?.Year ||
                await Sql.Select(Sql.MonthNullable(date)).SingleAsync(session) != date?.Month ||
                await Sql.Select(Sql.DayNullable(date)).SingleAsync(session) != date?.Day ||
                await Sql.Select(Sql.ExtractNullable(date, SqlDatePart.Day)).SingleAsync(session) != date?.Day ||
                await Sql.Select(Sql.ExtractLargeNullable(date, SqlDatePart.Day)).SingleAsync(session) != date?.Day ||
                await Sql.Select(Sql.DateDiffNullable(SqlDatePart.Day, date, date)).SingleAsync(session) != (date.HasValue ? 0 : (int?)null))
                throw new Exception("Date arithmetic or a date/time part lost its value or SQL NULL.");
        }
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

    internal static async Task GeneratedSeries(OrmSession session)
    {
        var upper = Sql.GenerateSeries(Sql.Literal(int.MaxValue - 2), Sql.Literal(int.MaxValue), Sql.Two()).As("s", "n");
        var values = await Sql.Select(upper.Column("n", SqlTypes.Int32)).From(upper).ToListAsync(session);
        if (!values.SequenceEqual([int.MaxValue - 2, int.MaxValue])) throw new Exception("The recursive series lost its signed Int32 output.");

        var lower = Sql.GenerateSeries(Sql.Literal(int.MinValue), Sql.Literal(int.MinValue + 2), Sql.Two()).WithOrdinality("pos");
        var numbered = await Sql.Select(lower.Column("pos", SqlTypes.Int64)).From(lower).ToListAsync(session);
        if (!numbered.SequenceEqual([1L, 2L])) throw new Exception("The recursive series lost its one-based Int64 ordinality.");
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
        foreach (double? number in new double?[] { -31.0, -1.25, null })
        {
            double? average = await Sql.Select(Sql.AvgDistinct(Sql.Value(number))).SingleAsync(session);
            double? sum = await Sql.Select(Sql.Sum(Sql.Value((float?)number))).SingleAsync(session);
            if (average != number || sum != number)
                throw new InvalidOperationException($"Floating AVG DISTINCT or SUM changed the value {number}: {average}, {sum}.");
        }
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
