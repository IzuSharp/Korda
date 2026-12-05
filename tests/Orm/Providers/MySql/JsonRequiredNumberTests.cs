using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonRequiredNumberTests
{
    internal static async Task Run(OrmSession session)
    {
        await CheckNullDocuments(session);
        var path = Sql.Literal("$[0]");
        foreach (decimal exact in new[] { decimal.MaxValue, decimal.MinValue, 0.0000000000000000000000000001m, -1.25m })
        {
            var document = Sql.JsonArray(Sql.Value(exact));
            var query = Sql.JsonQuery(document, path).Returning(SqlTypes.Decimal);
            var value = Sql.JsonValue(document, path).Returning(SqlTypes.NullableDecimal);
            var wrapped = Sql.JsonQuery(document, path).WithUnconditionalWrapper().Returning(SqlTypes.Decimal)
                .DefaultOnError(Sql.Value(-exact));
            if (await Sql.Select(query).SingleAsync(session) != exact || await Sql.Select(value).SingleAsync(session) != exact ||
                await Sql.Select(wrapped).SingleAsync(session) != -exact)
                throw new Exception("An unconstrained decimal constructed from " + exact + " lost magnitude or scale.");
        }
        var unsignedDocument = Sql.JsonArray(Sql.Literal(ulong.MaxValue));
        if (await Sql.Select(Sql.JsonValue(unsignedDocument, path).Returning(SqlTypes.Decimal)).SingleAsync(session) != ulong.MaxValue)
            throw new Exception("A constructed unsigned JSON integer changed on conversion to decimal.");

        await Check(SqlTypes.Int8, "-128", sbyte.MinValue, "128", (sbyte)-7, (sbyte)9);
        await Check(SqlTypes.UInt8, "255", byte.MaxValue, "256", (byte)7, (byte)9);
        await Check(SqlTypes.Int16, "-32768", short.MinValue, "32768", (short)-7, (short)9);
        await Check(SqlTypes.UInt16, "65535", ushort.MaxValue, "65536", (ushort)7, (ushort)9);
        await Check(SqlTypes.Int32, "-2147483648", int.MinValue, "2147483648", -7, 9);
        await Check(SqlTypes.UInt32, "4294967295", uint.MaxValue, "4294967296", 7u, 9u);
        await Check(SqlTypes.Int64, "-9223372036854775808", long.MinValue, "9223372036854775808", -7L, 9L);
        await Check(SqlTypes.UInt64, "18446744073709551615", ulong.MaxValue, "18446744073709551616", 7uL, 9uL);
        await Check(SqlTypes.Float32, "1.00000011920928955078125", float.BitIncrement(1f), "3.4028236e38", -7.25f, 9.25f);
        await Check(SqlTypes.Float64, "1.0000000000000002", double.BitIncrement(1d), "1e309", -7.25, 9.25);
        await Check(SqlTypes.Decimal.Precision(3), "-9.5", -10m, "999.5", -7m, 9m);
        var threeDigits = SqlTypes.NullableDecimal.Precision(3);
        var half = Sql.Value(JsonText.Parse("""{"n":9.5}"""));
        if (await Sql.Select(Sql.JsonQuery(half, Sql.Value("$.n")).Returning(threeDigits)).SingleAsync(session) != 10m)
            throw new Exception("NUMERIC(3) did not round to zero fractional digits.");
        await Check(SqlTypes.Decimal.Precision(7, 2), "9.995", 10.00m, "99999.995", -7.25m, 9.25m);

        async Task Check<T>(SqlType<T> type, string input, T expected, string overflow, T empty, T error)
            where T : struct, IEquatable<T>
        {
            var path = Sql.Literal("$.n");
            Field<T> Field(JsonText? doc) => Sql.JsonValue(Sql.Value(doc, Sql.GetDataType<JsonText?>()), path).Returning(type);
            static JsonText Number(string text) => JsonText.Parse("{\"n\":" + text + "}");

            foreach (var doc in new JsonText?[] { null, Number("null"), JsonText.Parse("{}"), Number(overflow) })
            {
                try { _ = await Sql.Select(Field(doc)).SingleAsync(session); }
                catch (KordaOrmException exception) when (exception.Code == "KORM-MAP-003" && exception.Operation == "Read") { continue; }
                throw new Exception($"Required {type.Descriptor.Id} accepted a SQL NULL result.");
            }

            async Task<T> WithDefaults(JsonText doc) => await Sql.Select(Field(doc)
                .DefaultOnEmpty(Sql.Value(empty, type)).DefaultOnError(Sql.Value(error, type))).SingleAsync(session);
            if (!(await WithDefaults(JsonText.Parse("{}"))).Equals(empty) || !(await WithDefaults(Number(overflow))).Equals(error) ||
                !(await WithDefaults(Number(input))).Equals(expected))
                throw new Exception($"Required {type.Descriptor.Id} changed the value or its selected fallback.");
        }
    }

    private static async Task CheckNullDocuments(OrmSession session)
    {
        var failures = new List<string>();
        foreach (bool captured in new[] { false, true })
        {
            var path = captured ? Sql.Value("$.n", SqlTypes.Text) : Sql.Literal("$.n", SqlTypes.Text);
            foreach (var (input, valueResult, queryResult) in new (string?, int?, int?)[]
            {
                (null, null, null), ("{}", 11, 11), ("{\"n\":null}", null, 13), ("{\"n\":17}", 17, 17)
            })
            {
                var document = Sql.Value(input is null ? (JsonText?)null : JsonText.Parse(input), Sql.GetDataType<JsonText?>());
                var onEmpty = Sql.Value<int?>(11);
                var onError = Sql.Value<int?>(13);
                var value = Sql.JsonValue(document, path).Returning(SqlTypes.NullableInt32).DefaultOnEmpty(onEmpty).DefaultOnError(onError);
                var query = Sql.JsonQuery(document, path).Returning(SqlTypes.NullableInt32).DefaultOnEmpty(onEmpty).DefaultOnError(onError);
                var actualValue = await Sql.Select(value).SingleAsync(session);
                var actualQuery = await Sql.Select(query).SingleAsync(session);
                if (actualValue != valueResult || actualQuery != queryResult)
                    failures.Add($"captured={captured}, document={input ?? "SQL NULL"}, VALUE={actualValue}, QUERY={actualQuery}");
            }
        }
        if (failures.Count != 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
    }
}
