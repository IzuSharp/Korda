using Korda.Orm;
using Korda.Orm.Execution;

internal static class JsonTemporalPrecisionTests
{
    internal static async Task Run(OrmSession session)
    {
        var path = Sql.Literal("$.n", SqlTypes.Text);
        await CapturedSelector(session);
        long quantum = TimeSpan.TicksPerSecond;
        for (int precision = 0; precision < 6; precision++, quantum /= 10)
        {
            var type = SqlTypes.Define<TimeOnly?>(SqlTypes.NullableTime.Descriptor with { Facets = new(Precision: precision) });
            var stamp = SqlTypes.Define<DateTime?>(SqlTypes.NullableTimestamp.Descriptor with { Facets = new(Precision: precision) });
            var original = new TimeOnly(12, 34, 56, 123, 456);
            var truncated = new TimeOnly(original.Ticks - original.Ticks % quantum);
            var early = new TimeOnly(1, 2, 3);
            var missing = Sql.JsonValue(Sql.Value(JsonText.Parse("{}")), path).Returning(type);
            if (await Sql.Select(missing.DefaultOnEmpty(Sql.Value<TimeOnly?>(early, type))).SingleAsync(session) != early)
                throw new Exception("An early-morning parameter was converted to midnight.");
            await Check(type, truncated, "12:34:56.123456", "-00:00:00.000001");
            await Check(stamp, new DateOnly(2024, 2, 29).ToDateTime(truncated), "2024-02-29 12:34:56.123456", "9999-12-31 23:59:59.500000");
        }

        async Task Check<T>(SqlType<T?> type, T expected, string valid, string outside) where T : struct
        {
            Field<T?> Extract(string document) => Sql.JsonValue(Sql.Value(JsonText.Parse(document)), path).Returning(type);
            var selected = Extract("{\"n\":\"" + valid + "\"}");
            var reject = Extract("{\"n\":\"" + outside + "\"}");
            var values = Sql.Cte("temporal_values", Sql.Select(selected.As("v")));
            var outer = values.As("j");
            var forwarded = await Sql.Select(Extract("{}").DefaultOnEmpty(outer.Column("v", type))).From(outer).With(values).SingleAsync(session);
            var fallback = await Sql.Select(reject.DefaultOnError(Sql.Value<T?>(expected, type))).SingleAsync(session);
            if (!EqualityComparer<T?>.Default.Equals(forwarded, expected) || !EqualityComparer<T?>.Default.Equals(fallback, expected) ||
                forwarded is DateTime { Kind: not DateTimeKind.Unspecified } || await Sql.Select(reject).SingleAsync(session) is not null ||
                await Sql.Select(Extract("{\"n\":null}").ErrorOnError()).SingleAsync(session) is not null)
                throw new Exception("JSON extraction changed the physical value or fallback at " + type.Descriptor);
        }
    }

    private static async Task CapturedSelector(OrmSession session)
    {
        var leap = new DateOnly(2024, 2, 29);
        var missing = new DateOnly(1980, 1, 1);
        var invalid = new DateOnly(1990, 1, 1);
        var document = Sql.Value(JsonText.Parse("""{"a.b":["2024-02-29",null],"bad":"no-date","two":[1,2]}"""));
        foreach (var (path, expected) in new (string, DateOnly?)[] {
            ("$.\"a.b\"[0]", leap), ("$.missing", missing), ("$.bad", invalid),
            ("$.two[*]", invalid), ("$.\"a.b\"[last]", null) })
        {
            var field = Sql.JsonValue(document, Sql.Value(path, SqlTypes.Text)).Returning(SqlTypes.NullableDate)
                .DefaultOnEmpty(Sql.Value((DateOnly?)missing)).DefaultOnError(Sql.Value((DateOnly?)invalid));
            if (await Sql.Select(field).SingleAsync(session) != expected)
                throw new Exception("Incorrect temporal outcome for captured JSON selector " + path);
        }
    }
}
