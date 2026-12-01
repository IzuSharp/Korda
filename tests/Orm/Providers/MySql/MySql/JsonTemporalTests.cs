using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

internal static class JsonTemporalTests
{
    internal static async Task Run(OrmSession session)
    {
        var type = SqlTypes.NullableDate;
        var path = Sql.Literal("$.n", SqlTypes.Text);
        Field<DateOnly?> Read(string document) => Sql.JsonValue(Sql.Value(JsonText.Parse(document)), path).Returning(type);
        var earliest = new DateOnly(1000, 1, 1);
        var leap = new DateOnly(2024, 2, 29);
        var invalid = Read("""{"n":"0000-00-00"}""");
        var cte = Sql.Cte("dates", Sql.Select(Read("""{"n":"2024-02-29"}""").As("d")));
        var dates = cte.As("j");
        if (await Sql.Select(dates.Column("d", type)).From(dates).With(cte).SingleAsync(session) != leap ||
            await Sql.Select(invalid.DefaultOnError(Sql.Literal<DateOnly?>(DateOnly.MaxValue, type))).SingleAsync(session) != DateOnly.MaxValue ||
            await Sql.Select(Read("{}").DefaultOnEmpty(Sql.Literal<DateOnly?>(earliest, type))).SingleAsync(session) != earliest ||
            await Sql.Select(Read("""{"n":"0999-12-31"}""")).SingleAsync(session) is not null ||
            await Sql.Select(Read("""{"n":null}""").ErrorOnError()).SingleAsync(session) is not null)
            throw new Exception("MySQL changed a JSON date, its outer mapping or a declared outcome.");

        var clockType = SqlTypes.NullableTime;
        Field<TimeOnly?> Clock(string token) => Sql.JsonValue(Sql.Value(JsonText.Parse("\"" + token + "\"")),
            Sql.Literal("$", SqlTypes.Text)).Returning(clockType);
        var precise = new TimeOnly(23, 59, 59, 999, 999);
        var clocks = Sql.Cte("clocks", Sql.Select(Clock("23:59:59.999999").As("t")));
        var source = clocks.As("j");
        if (await Sql.Select(source.Column("t", clockType)).From(source).With(clocks).SingleAsync(session) != precise ||
            await Sql.Select(Clock("-00:00:00.000001").DefaultOnError(Sql.Literal<TimeOnly?>(precise, clockType))).SingleAsync(session) != precise ||
            await Sql.Select(Clock("24:00:00")).SingleAsync(session) is not null)
            throw new Exception("MySQL changed a JSON time-of-day, its microseconds or its duration fallback.");

        try { _ = await Sql.Select(invalid.ErrorOnError()).SingleAsync(session); }
        catch (MySqlException error) when (error.Number == 1690 && error.SqlState == "22003") { return; }
        throw new Exception("MySQL accepted a zero date with ERROR ON ERROR.");
    }
}
