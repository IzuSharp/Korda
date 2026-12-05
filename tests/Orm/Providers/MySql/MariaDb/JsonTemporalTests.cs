using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class MariaJsonTemporalTests
{
    internal static async Task Run(OrmSession session)
    {
        await FrozenWildcardDate(session);
        var date = new DateOnly(2024, 2, 29);
        var time = new TimeOnly(23, 59, 59, 123, 456);
        var stamp = date.ToDateTime(time, DateTimeKind.Unspecified);
        await Typed(SqlTypes.NullableDate, date, "2024-02-29", "2024-02-29junk");
        await Typed(SqlTypes.NullableTime, time, "23:59:59.123456", "-00:00:00.000001");
        await Typed(SqlTypes.NullableTimestamp, stamp, "2024-02-29T23:59:59.123456", "9999-12-31 23:59:59.500000");

        async Task Typed<T>(SqlType<T?> type, T expected, string valid, string invalid) where T : struct
        {
            var path = Sql.Literal("$.n", SqlTypes.Text);
            Field<T?> Field(string json) => Sql.JsonValue(Sql.Value(JsonText.Parse(json)), path).Returning(type);
            var selected = Field("{\"n\":\"" + valid + "\"}");
            var bad = Field("{\"n\":\"" + invalid + "\"}");
            var stored = Sql.Cte("temporal_defaults", Sql.Select(selected.As("v"), Sql.Literal<T?>(null, type).As("nothing")));
            var outer = stored.As("j");
            var missing = Field("{}").DefaultOnEmpty(outer.Column("v", type)).ErrorOnError();
            var fallback = bad.ErrorOnEmpty().DefaultOnError(outer.Column("nothing", type));
            var result = await Sql.Select(missing).From(outer).With(stored).SingleAsync(session);
            if (!EqualityComparer<T?>.Default.Equals(result, expected) ||
                result is DateTime { Kind: not DateTimeKind.Unspecified } ||
                await Sql.Select(fallback).From(outer).With(stored).SingleAsync(session) is not null ||
                await Sql.Select(Field("{\"n\":null}").ErrorOnEmpty().ErrorOnError()).SingleAsync(session) is not null)
                throw new Exception("MariaDB lost a temporal result, a qualified outer default, or a typed JSON null.");
            try { _ = await Sql.Select(bad.ErrorOnError()).SingleAsync(session); }
            catch (MySqlException ex) when (ex.Number == 1242 && ex.SqlState == "21000") { return; }
            throw new Exception("A lossy MariaDB temporal conversion reached the result reader.");
        }
    }

    private static async Task FrozenWildcardDate(OrmSession session)
    {
        DateOnly? empty = new DateOnly(1991, 1, 1), invalid = new DateOnly(1992, 1, 1);
        var path = Sql.Literal("$.v[*]");
        Field<DateOnly?> Read(string? document) =>
            Sql.JsonValue(Sql.Value(document is null ? (JsonText?)null : Sql.Json(document)), path)
                .Returning(SqlTypes.NullableDate).DefaultOnEmpty(Sql.Literal(empty)).DefaultOnError(Sql.Literal(invalid));
        foreach (var (json, expected) in new (string?, DateOnly?)[]
        {
            (null, null), ("{}", empty), ("""{"v":[]}""", empty), ("""{"v":[null]}""", null),
            ("""{"v":["2024-02-29"]}""", new DateOnly(2024, 2, 29)),
            ("""{"v":"2024-02-29","ignored":"now"}""", new DateOnly(2024, 2, 29)),
            ("""{"v":["2024-02-30"]}""", invalid), ("""{"v":[["2024-02-29"]]}""", invalid),
            ("""{"v":["now","2024-02-29"]}""", invalid)
        })
            if (await Sql.Select(Read(json)).SingleAsync(session) != expected)
                throw new InvalidDataException($"MariaDB JSON_VALUE date wildcard changed its result for {json}.");

        var dependent = Sql.Select(Read("""{"v":["now"]}"""));
        if ((await dependent.Where(Sql.False()).ToListAsync(session)).Count != 0)
            throw new InvalidDataException("A skipped wildcard projection produced a row.");
        try { _ = await dependent.SingleAsync(session); }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001" &&
            error.Operation == "document.mysql-family.json-path.temporal-transaction-start") { return; }
        throw new InvalidDataException("A selected relative date lost its transaction-start diagnostic.");
    }
}
