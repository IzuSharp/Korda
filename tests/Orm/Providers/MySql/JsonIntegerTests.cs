using System.Globalization;
using System.Numerics;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonIntegerTests
{
    internal static async Task Run(OrmSession session, DatabaseFamily family)
    {
        await ConstructedExactIntegers(session);
        await Check(SqlTypes.NullableInt8, sbyte.MinValue, sbyte.MaxValue);
        await Check(SqlTypes.NullableUInt8, byte.MinValue, byte.MaxValue);
        await Check(SqlTypes.NullableInt16, short.MinValue, short.MaxValue);
        await Check(SqlTypes.NullableUInt16, ushort.MinValue, ushort.MaxValue);
        await Check(SqlTypes.NullableInt32, int.MinValue, int.MaxValue);
        await Check(SqlTypes.NullableUInt32, uint.MinValue, uint.MaxValue);
        await Check(SqlTypes.NullableInt64, long.MinValue, long.MaxValue);
        await Check(SqlTypes.NullableUInt64, ulong.MinValue, ulong.MaxValue);

        async Task Check<T>(SqlType<T?> type, T minimum, T maximum) where T : struct, IBinaryInteger<T>
        {
            var path = Sql.Literal("$.n", SqlTypes.Text);
            Field<T?> Value(string number) => Sql.JsonValue(Sql.Value(JsonText.Parse("{\"n\":" + number + "}")), path).Returning(type);
            var high = Value(maximum.ToString(null, CultureInfo.InvariantCulture));
            if (await Sql.Select(high).SingleAsync(session) != maximum)
                throw new Exception("Incorrect upper endpoint for JSON_VALUE " + type.Descriptor.Id);
            var low = Value(minimum.ToString(null, CultureInfo.InvariantCulture));
            var cte = Sql.Cte("json_numbers", Sql.Select(low.As("n")));
            var table = cte.As("j");
            if (await Sql.Select(table.Column("n", type)).From(table).With(cte).SingleAsync(session) != minimum)
                throw new Exception("The forwarded JSON_VALUE lost the declared integer width " + type.Descriptor.Id);
            string overflow = (BigInteger.CreateChecked(maximum) + 1).ToString(CultureInfo.InvariantCulture);
            var choice = Value(overflow).DefaultOnError(Sql.Literal<T?>(T.One, type));
            if (await Sql.Select(choice).SingleAsync(session) != T.One || await Sql.Select(Value(overflow)).SingleAsync(session) is not null)
                throw new Exception("Unchecked JSON_VALUE overflow for " + type.Descriptor.Id);
            var missing = Sql.JsonValue(Sql.Value(JsonText.Parse("{}")), path).Returning(type);
            // Both outer aliases would collide with successive private JSON_TABLE aliases.
            var source = Sql.Cte("json_fallbacks", Sql.Select(low.As("n"), high.As("sig")));
            var first = source.As("k");
            var second = source.As("q0s");
            async Task<T?> SelectFallback(Field<T?> field)
                => await Sql.Select(field.DefaultOnEmpty(first.Column("n", type))
                    .DefaultOnError(second.Column("sig", type))).From(first).CrossJoin(second).With(source).SingleAsync(session);
            if (await SelectFallback(missing) != minimum || await SelectFallback(Value(overflow)) != maximum ||
                await SelectFallback(Value("null")) is not null || await SelectFallback(Value("1")) != T.One)
                throw new Exception(family + " JSON_VALUE shadowed a correlated integer default for " + type.Descriptor.Id);
            var onEmpty = Sql.Value<T?>(minimum, type);
            var onError = Sql.Value<T?>(maximum, type);
            if (await Sql.Select(missing.DefaultOnEmpty(onEmpty).DefaultOnError(onError)).SingleAsync(session) != minimum ||
                await Sql.Select(Value(overflow).DefaultOnEmpty(onEmpty).DefaultOnError(onError)).SingleAsync(session) != maximum ||
                await Sql.Select(Value(overflow).DefaultOnError(Sql.Value<T?>(null, type))).SingleAsync(session) is not null)
                throw new Exception(family + " integer JSON fallback lost its bound value or width " + type.Descriptor.Id);
        }
    }

    private static async Task ConstructedExactIntegers(OrmSession session)
    {
        var path = Sql.Literal("$[0]");
        var limit = BigInteger.Pow(10, 65) - 1;
        foreach (var integer in new[] { -limit, (BigInteger.One << 91) + 1, limit })
        {
            var document = Sql.JsonArray(Sql.Value(integer));
            var selected = Sql.JsonValue(document, path).Returning(SqlTypes.DecimalInteger);
            var serialized = Sql.JsonQuery(document, path).WithConditionalWrapper().Returning(SqlTypes.NullableDecimalInteger);
            var wrapped = Sql.JsonQuery(document, path).WithUnconditionalWrapper().Returning(SqlTypes.DecimalInteger)
                .DefaultOnError(Sql.Value(-integer));
            if (await Sql.Select(selected).SingleAsync(session) != integer ||
                await Sql.Select(serialized).SingleAsync(session) != integer ||
                await Sql.Select(wrapped).SingleAsync(session) != -integer)
                throw new Exception("A constructed integer lost digits or selected the wrong wrapper outcome.");
        }

        var none = Sql.Value((long?)null);
        var jsonNull = Sql.JsonArray(none);
        var absent = Sql.JsonArray(none).AbsentOnNull();
        var error = Sql.Literal((BigInteger?)limit);
        var empty = Sql.Value((BigInteger?)(-limit));
        var nullQuery = await Sql.Select(Sql.JsonQuery(jsonNull, path).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(empty).DefaultOnError(error)).SingleAsync(session);
        var nullValue = await Sql.Select(Sql.JsonValue(jsonNull, path).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(empty).DefaultOnError(error)).SingleAsync(session);
        var absentValue = await Sql.Select(Sql.JsonValue(absent, path).Returning(SqlTypes.NullableDecimalInteger)
            .DefaultOnEmpty(empty).DefaultOnError(error)).SingleAsync(session);
        var unsigned = await Sql.Select(Sql.JsonQuery(Sql.JsonArray(Sql.Literal(ulong.MaxValue)), path)
            .Returning(SqlTypes.DecimalInteger)).SingleAsync(session);
        if (nullQuery != limit || nullValue is not null || absentValue != -limit || unsigned != ulong.MaxValue)
            throw new Exception($"Constructed integer QUERY null={nullQuery}, VALUE null={nullValue}, absent={absentValue}, UInt64={unsigned}.");

        const decimal whole = -9999999999999999999999999999m;
        var integral = Sql.JsonArray(Sql.Value(whole, SqlTypes.Decimal.Precision(28)));
        var optionalIntegral = Sql.JsonArray(Sql.Value((decimal?)whole, SqlTypes.NullableDecimal.Precision(28, 0)));
        var numeric = Sql.JsonArray(Sql.Value((decimal?)-0.0000000000000000000000000001m, SqlTypes.NullableDecimal.Precision(28, 28)));
        if (await Sql.Select(Sql.JsonValue(integral, path).Returning(SqlTypes.DecimalInteger)).SingleAsync(session) != new BigInteger(whole) ||
            await Sql.Select(Sql.JsonQuery(optionalIntegral, path).Returning(SqlTypes.NullableDecimalInteger)).SingleAsync(session) != new BigInteger(whole) ||
            await Sql.Select(Sql.JsonQuery(numeric, path).Returning(SqlTypes.Decimal)).SingleAsync(session) != -0.0000000000000000000000000001m)
            throw new Exception("The declared fixed-point source lost significant digits in a JSON result.");
        try
        {
            _ = await Sql.Select(Sql.JsonQuery(numeric, path).Returning(SqlTypes.DecimalInteger)).SingleAsync(session);
            throw new Exception("A fractional JSON value was accepted as an exact integer.");
        }
        catch (KordaOrmException e) when (e.Code is "KORM-DIALECT-001" or "KORM-MAP-003") { }

        var rows = Sql.Values(Sql.Row(Sql.Value((BigInteger?)null)), Sql.Row(Sql.Value((BigInteger?)(-limit))),
            Sql.Row(Sql.Value((BigInteger?)limit)));
        var inputs = Sql.Cte("integer_inputs", Sql.Select(rows.Column("c1", SqlTypes.NullableDecimalInteger).As("n")).From(rows));
        var row = inputs.As("j");
        var n = row.Column("n", SqlTypes.NullableDecimalInteger);
        var fromRow = Sql.JsonArray(n);
        var collected = await Sql.Select(Sql.JsonValue(fromRow, path).Returning(SqlTypes.NullableDecimalInteger))
            .From(row).With(inputs).OrderBy(n.Asc()).ToListAsync(session);
        var absentFromRow = await Sql.Select(Sql.JsonQuery(fromRow.AbsentOnNull(), path).Returning(SqlTypes.DecimalInteger)
                .DefaultOnEmpty(Sql.Literal(BigInteger.One)))
            .From(row).With(inputs).OrderBy(n.Asc()).ToListAsync(session);
        if (!collected.SequenceEqual(new BigInteger?[] { null, -limit, limit }) ||
            !absentFromRow.SequenceEqual(new[] { BigInteger.One, -limit, limit }))
            throw new Exception("A JSON_TABLE alias hid its input row or lost its absent-on-null outcome.");
    }
}
