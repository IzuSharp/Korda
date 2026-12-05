using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task IntegerValues(OrmSession session, NpgsqlConnection connection, PostgreSqlServices services)
    {
        async Task Project<T>(T value, string wire) where T : struct
        {
            Check(EqualityComparer<T>.Default.Equals(await Sql.Select(Sql.Value(value)).SingleAsync(session), value));
            Check(EqualityComparer<T>.Default.Equals(await Sql.Select(Sql.Literal(value)).SingleAsync(session), value));
            Check(await Sql.Select(Sql.Value((T?)null)).SingleAsync(session) is null);
            Check(await Sql.Select(Sql.Literal((T?)null)).SingleAsync(session) is null);
            await using var command = connection.CreateCommand();
            var type = Sql.GetDataType<T>();
            command.Parameters.Add(services.Parameters.Create(command, type, value, new(default, -1, 0, "", type.Descriptor)));
            command.CommandText = "SELECT pg_typeof($1)::text";
            await command.PrepareAsync();
            Check((string?)await command.ExecuteScalarAsync() == wire);
        }

        await Project(sbyte.MinValue, "smallint");
        await Project(sbyte.MaxValue, "smallint");
        await Project(byte.MaxValue, "smallint");
        await Project(ushort.MaxValue, "integer");
        await Project(uint.MaxValue, "bigint");
        await Project((BigInteger.One << 111) + 1, "numeric");
        var limit = BigInteger.Pow(10, 131072);
        foreach (var extreme in new[] { limit - 1, 1 - limit })
            Check(await Sql.Select(Sql.Value(extreme)).SingleAsync(session) == extreme);
        var wideType = SqlTypes.DecimalInteger;
        foreach (var invalid in new[] { -limit, limit })
            Reject("KORM-BIND-005", () => services.ValidateValue(wideType, invalid, new(default, -1, 0, "", wideType.Descriptor)));

        var path = Sql.Literal("$.n");
        await CheckNarrowResult(SqlTypes.Int8, sbyte.MinValue, "-128", "128");
        await CheckNarrowResult(SqlTypes.UInt8, byte.MaxValue, "255", "-1");
        await CheckNarrowResult(SqlTypes.UInt16, ushort.MaxValue, "65535", "65536");
        await CheckNarrowResult(SqlTypes.UInt32, uint.MaxValue, "4294967295", "4294967296");

        async Task CheckNarrowResult<T>(SqlType<T> type, T expected, string accepted, string overflow) where T : struct
        {
            var good = Sql.Value(Sql.Json("{\"n\":" + accepted + "}"));
            var bad = Sql.Value(Sql.Json("{\"n\":" + overflow + "}"));
            var empty = Sql.Value(Sql.Json("{}"));
            var fallback = Sql.Value(expected, type);
            Check(EqualityComparer<T>.Default.Equals(await Sql.Select(Sql.JsonValue(good, path).Returning(type)).SingleAsync(session), expected));
            Check(EqualityComparer<T>.Default.Equals(await Sql.Select(Sql.JsonQuery(empty, path).Returning(type).DefaultOnEmpty(fallback)).SingleAsync(session), expected));
            Reject("KORM-TYPE-005", () => Sql.Select(Sql.JsonQuery(bad, path).Returning(type).DefaultOnError(fallback)).Single(session));
        }

        var wideDefault = -(BigInteger.One << 160) + 23;
        var defaults = Sql.Value(Sql.Json("""{"bad":{}}"""));
        Check(await Sql.Select(Sql.JsonValue(defaults, path).Returning(SqlTypes.DecimalInteger)
            .DefaultOnEmpty(Sql.Value(wideDefault))).SingleAsync(session) == wideDefault);
        Check(await Sql.Select(Sql.JsonQuery(defaults, Sql.Literal("$.bad")).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnError(Sql.Value((BigInteger?)wideDefault))).SingleAsync(session) == wideDefault);
        Check(await Sql.Select(Sql.JsonValue(defaults, path).Returning(SqlTypes.NullableDecimal)
            .DefaultOnEmpty(Sql.Value((decimal?)-1234.567m))).SingleAsync(session) == -1234.567m);

        var json = Sql.Value(Sql.Json("""{"n":1.245}"""));
        Check(await Sql.Select(Sql.JsonValue(json, path).Returning(SqlTypes.Decimal)).SingleAsync(session) == 1.245m);
        Check(await Sql.Select(Sql.JsonQuery(json, path).Returning(SqlTypes.Decimal.Precision(6, 2))).SingleAsync(session) == 1.25m);
        Check(await Sql.Select(Sql.JsonValue(Sql.Value(Sql.Json("""{"n":-1.5}""")), path)
            .Returning(SqlTypes.NullableDecimal.Precision(3))).SingleAsync(session) == -2m);
        var wide = (BigInteger.One << 111) + 1;
        var document = Sql.Value(Sql.Json("{\"n\":" + wide.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}"));
        Check(await Sql.Select(Sql.JsonQuery(document, path).Returning(wideType)).SingleAsync(session) == wide);
        Reject("KORM-TYPE-005", () => Sql.Select(Sql.JsonValue(json, path).Returning(wideType)).Single(session));

        foreach (var number in new[] { "79228162514264337593543950335.0", "-79228162514264337593543950335.0" })
        {
            var payload = Sql.Value(Sql.Json("{\"n\":" + number + "}"));
            Reject("KORM-TYPE-005", () => Sql.Select(Sql.JsonQuery(payload, path).Returning(SqlTypes.Decimal)).Single(session));
        }
        Check(await Sql.Select(Sql.JsonQuery(Sql.Value(Sql.Json("79228162514264337593543950335")), Sql.Literal("$"))
            .Returning(SqlTypes.Decimal)).SingleAsync(session) == decimal.MaxValue);

        foreach (var (number, expected) in new[] {
            ("7922816251426433759354395100.0", 7922816251426433759354395100m),
            ("-7922.8162514264337593544011590", -7922.816251426433759354401159m) })
        {
            var payload = Sql.Value(Sql.Json("{\"n\":" + number + "}"));
            Check(await Sql.Select(Sql.JsonQuery(payload, path).Returning(SqlTypes.Decimal)).SingleAsync(session) == expected);
        }

        await using var wires = connection.CreateCommand();
        wires.CommandText = """
            SELECT 7::int2,7::int4,7::int8,(-129)::int8,128::int8,(-1)::int2,
                   256::int8,65536::int8,4294967296::int8,0.5::float8,'42'::text,
                   7.00::numeric,7.01::numeric,'NaN'::numeric,'Infinity'::numeric,
                   (repeat('9',131072) || '.1')::numeric
            """;
        await using var row = await wires.ExecuteReaderAsync();
        Check(await row.ReadAsync());
        void CheckWires<T>(SqlType<T> type, T seven, params int[] overflows)
        {
            var decode = services.BindReader<T>(type.Descriptor);
            for (int i = 0; i < 3; i++) Check(EqualityComparer<T>.Default.Equals(decode(row, i), seven));
            foreach (var ordinal in overflows) Reject("KORM-TYPE-005", () => decode(row, ordinal));
            Reject("KORM-MAP-002", () => decode(row, 9));
            Reject("KORM-MAP-002", () => decode(row, 10));
        }
        CheckWires(SqlTypes.Int8, (sbyte)7, 3, 4);
        CheckWires(SqlTypes.UInt8, (byte)7, 5, 6);
        CheckWires(SqlTypes.UInt16, (ushort)7, 5, 7);
        CheckWires(SqlTypes.UInt32, 7u, 5, 8);
        CheckWires(SqlTypes.DecimalInteger, new BigInteger(7), 12, 13, 14, 15);
        Check(services.BindReader<BigInteger>(wideType.Descriptor, "postgresql.decimal-integer.exact.v1")(row, 11) == 7);
        static void Reject(string code, Action action)
        {
            try { action(); }
            catch (KordaOrmException error) when (error.Code == code) { return; }
            throw new Exception("Expected " + code);
        }
    }
}
