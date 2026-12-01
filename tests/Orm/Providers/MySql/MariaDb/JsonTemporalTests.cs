using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class MariaJsonTemporalTests
{
    internal static async Task Run(OrmSession session)
    {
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
}
