using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task OffsetDateTimes(NpgsqlConnection connection)
    {
        var instant = new DateTimeOffset(2024, 2, 29, 12, 34, 56, TimeSpan.Zero).AddMicroseconds(123456);
        var cte = Sql.Cte("observations", Sql.Select(Sql.OffsetDateTime(instant).As("n")));
        var source = cte.As("o");
        var forwarded = Sql.Select(Sql.OffsetDateTime(source.Column("n", SqlTypes.TimestampTz))).From(source).With(cte);
        var clock = Sql.Select(Sql.CurrentOffsetDateTime().As("observed"));
        await using var transaction = await connection.BeginTransactionAsync();
        await using var session = await PostgreSqlSession.BorrowAsync(connection, transaction);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        foreach (var (zone, seconds) in new[] { ("UTC", 0), ("Asia/Tokyo", 32400) })
        {
            command.CommandText = $"SET LOCAL TIME ZONE '{zone}'";
            await command.ExecuteNonQueryAsync();
            var returned = await clock.SingleAsync(session);
            Check(returned.Offset == TimeSpan.Zero && returned == await Sql.Select(Sql.CurrentInstant()).SingleAsync(session));
            Check((await forwarded.SingleAsync(session)).EqualsExact(instant));
            Check(await Sql.Select(Sql.OffsetDateTimeNullable((DateTimeOffset?)null)).SingleAsync(session) is null);

            var sql = SqlRenderer.Render(clock, PostgreSqlProfile.Create()).Sql;
            command.CommandText = "SELECT pg_typeof(observed) = 'timestamptz'::regtype, observed = CURRENT_TIMESTAMP, " +
                "EXTRACT(TIMEZONE FROM observed)::integer FROM (" + sql + ") AS clock";
            await using var row = await command.ExecuteReaderAsync();
            Check(await row.ReadAsync() && row.GetBoolean(0) && row.GetBoolean(1) && row.GetInt32(2) == seconds);
        }
        try
        {
            _ = Sql.OffsetDateTime(instant.ToOffset(TimeSpan.FromHours(9)));
            throw new Exception("A supplied nonzero offset cannot be preserved by PostgreSQL timestamptz.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-005") { }
        var defaultProfile = PostgreSqlProfile.Create();
        var utc = defaultProfile with { Settings = defaultProfile.Settings.Add("TimeZone", "UTC") };
        var services = new PostgreSqlServices(utc, PostgreSqlServices.DefaultCodecs);
        try
        {
            await using var mismatch = OrmSession.Borrow(connection, utc, services, transaction);
            throw new Exception("A UTC profile accepted the Tokyo session.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-EXEC-001" && e.Operation == "Execute") { }
        command.CommandText = "SET LOCAL TIME ZONE 'UTC'";
        await command.ExecuteNonQueryAsync();
        await using var scoped = OrmSession.Borrow(connection, utc, services, transaction);
        var extract = Sql.Select(Sql.Extract(new DateTimeOffset(2024, 2, 29, 23, 0, 0, TimeSpan.Zero), SqlDatePart.Day));
        Check(await extract.SingleAsync(scoped) == 29);
        command.CommandText = "SET LOCAL TIME ZONE 'Asia/Tokyo'";
        await command.ExecuteNonQueryAsync();
        try
        {
            await extract.SingleAsync(scoped);
            throw new Exception("An existing UTC session read a day from a different time zone.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-EXEC-001" && e.Operation == "Execute") { }
        command.CommandText = "SET LOCAL TIME ZONE 'UTC'";
        await command.ExecuteNonQueryAsync();
        Check(await extract.SingleAsync(scoped) == 29);
        await transaction.RollbackAsync();
    }
}
