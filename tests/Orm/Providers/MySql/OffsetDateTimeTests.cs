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

        ScalarTests.Reject("KORM-BIND-005", () => Sql.OffsetDateTime(input.ToOffset(TimeSpan.FromHours(2))));
        var badZone = services.Profile with { Settings = services.Profile.Settings.SetItem("time_zone", "+01:00") };
        ScalarTests.Reject("KORM-DIALECT-003", () => SqlRenderer.Render(Sql.Select(Sql.OffsetDateTime(input)), badZone));
    }
}
