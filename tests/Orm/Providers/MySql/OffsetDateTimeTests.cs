using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;

internal static class OffsetDateTimeTests
{
    internal static async Task Run(OrmSession session, MySqlServices services)
    {
        var input = new DateTimeOffset(2024, 2, 29, 12, 34, 56, TimeSpan.Zero).AddMicroseconds(123456);
        var cte = Sql.Cte("utc_input", Sql.Select(Sql.OffsetDateTime(input).As("utc_value")));
        var source = cte.As("t");
        var query = Sql.Select(Sql.OffsetDateTime(source.Column("utc_value", SqlTypes.TimestampTz))).From(source).With(cte);
        if (!(await query.SingleAsync(session)).EqualsExact(input) ||
            await Sql.Select(Sql.OffsetDateTime("2024-02-29T12:34:56.123456Z")).SingleAsync(session) != input ||
            await Sql.Select(Sql.OffsetDateTimeNullable((DateTimeOffset?)null)).SingleAsync(session) is not null)
            throw new Exception("A UTC constructor changed the supplied instant, its microseconds or SQL NULL.");

        var path = Sql.Literal("$[0]");
        var utc3 = SqlTypes.NullableTimestampTz.Precision(3);
        var expected = DateTimeOffset.FromUnixTimeSeconds(1).AddMilliseconds(123);
        var document = Sql.JsonArray(Sql.Value((DateTimeOffset?)expected, utc3));
        var chosen = Sql.JsonQuery(document, path).WithUnconditionalWrapper().Returning(SqlTypes.TimestampTz);
        var forwarded = Sql.Cte("utc_document", Sql.Select(chosen.As("v")));
        var row = forwarded.As("j");
        var result = await Sql.Select(row.Column("v", SqlTypes.TimestampTz)).From(row).With(forwarded).SingleAsync(session);
        var nested = Sql.JsonArray(Sql.JsonArray(row.Column("v", SqlTypes.TimestampTz)));
        var correlated = Sql.JsonQuery(nested, Sql.Literal("$[0][0]")).Returning(SqlTypes.TimestampTz);
        if (!(await Sql.Select(correlated).From(row).With(forwarded).SingleAsync(session)).EqualsExact(expected))
            throw new Exception("The nested JSON constructor failed to recover its outer UTC timestamp.");
        if (!result.EqualsExact(expected) ||
            !(await Sql.Select(Sql.JsonValue(document, path).Returning(SqlTypes.TimestampTz)).SingleAsync(session)).EqualsExact(expected))
            throw new Exception("SQL/JSON lost the instant or UTC offset of a stored result.");

        var nullDocument = Sql.JsonArray(Sql.Value((DateTimeOffset?)null, utc3));
        var onError = Sql.Literal((DateTimeOffset?)input, SqlTypes.NullableTimestampTz);
        var q = Sql.JsonQuery(nullDocument, path).Returning(SqlTypes.NullableTimestampTz).DefaultOnError(onError);
        var v = Sql.JsonValue(nullDocument, path).Returning(SqlTypes.NullableTimestampTz).DefaultOnError(onError);
        if (await Sql.Select(q).SingleAsync(session) != input || await Sql.Select(v).SingleAsync(session) is not null)
            throw new Exception("SQL/JSON confused a serialized null UTC timestamp with a scalar SQL NULL.");

        ScalarTests.Reject("KORM-BIND-005", () => Sql.OffsetDateTime(input.ToOffset(TimeSpan.FromHours(2))));
        var badZone = services.Profile with { Settings = services.Profile.Settings.SetItem("time_zone", "+01:00") };
        ScalarTests.Reject("KORM-DIALECT-003", () => SqlRenderer.Render(Sql.Select(Sql.OffsetDateTime(input)), badZone));
    }
}
