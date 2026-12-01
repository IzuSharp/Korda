using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class CurrentInstantTests
{
    internal static async Task Run(OrmSession session, MySqlConnection db, MySqlServices services)
    {
        // The upstream zero-argument currentTimestamp() has whole-second precision on both engines.
        var expected = DateTimeOffset.FromUnixTimeSeconds(1_735_689_599);
        await using var command = db.CreateCommand();
        command.CommandText = "SET SESSION timestamp=1735689599.123456";
        await command.ExecuteNonQueryAsync();
        try
        {
            var clock = Sql.CurrentInstant();
            var cte = Sql.Cte("clocks", Sql.Select(clock.As("observed")));
            var alias = cte.As("t");
            var query = Sql.Select(alias.Column("observed", SqlTypes.TimestampTz)).From(alias).With(cte);
            var actual = await query.SingleAsync(session);
            var offsetClock = await Sql.Select(Sql.CurrentOffsetDateTime()).SingleAsync(session);
            if (!actual.EqualsExact(expected) || !offsetClock.EqualsExact(expected))
                throw new Exception($"Expected the zero-offset statement clock {expected:O}, received {actual:O}.");

            command.CommandText = SqlRenderer.Render(Sql.Select(clock), services.Profile).Sql;
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync() || ((MySqlDbColumn)reader.GetColumnSchema()[0]).ProviderType != MySqlDbType.DateTime)
                throw new Exception("Expected the native UTC clock to return DATETIME.");
            ScalarTests.Reject("KORM-MAP-002", () => services.BindRawReader<DateTimeOffset>(reader, 0, new(0, "clock", typeof(DateTimeOffset), false)));
        }
        finally
        {
            command.CommandText = "SET SESSION timestamp=DEFAULT";
            await command.ExecuteNonQueryAsync();
        }
    }
}
