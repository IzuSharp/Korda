using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class TemporalValuesTests
{
    internal static async Task Run(OrmSession session, MySqlConnection connection, MySqlServices services)
    {
        await Faceted(session, connection, services.Profile);
        var tz = SqlTypes.NullableTimestampTz;
        var interval = SqlTypes.NullableDayToSecond;
        var instant = new DateTimeOffset(2024, 2, 29, 12, 34, 56, TimeSpan.Zero).AddMicroseconds(123456);
        var duration = TimeSpan.FromDays(-2).Subtract(TimeSpan.FromMicroseconds(1));
        var zero = DateTimeOffset.FromUnixTimeSeconds(1);
        var direct = await Sql.Select(Sql.Literal(instant, SqlTypes.TimestampTz)).SingleAsync(session);
        if (!direct.EqualsExact(instant)) throw new Exception("The direct structural UTC literal lost its offset or precision.");
        var utcType = SqlTypes.Define<DateTime>(new(new("timestamptz"), typeof(DateTime), SqlNullability.NonNull, new(Precision: 6)));
        var utc = await Sql.Select(Sql.Literal(instant.UtcDateTime, utcType)).SingleAsync(session);
        if (utc.Kind != DateTimeKind.Utc || utc != instant.UtcDateTime) throw new Exception("The direct UTC DateTime literal lost its kind or precision.");
        var table = Sql.Values(
            Sql.Row(Sql.Literal(1), Sql.Value<DateTimeOffset?>(null, tz), Sql.Value<TimeSpan?>(null, interval)),
            Sql.Row(Sql.Literal(2), Sql.Value<DateTimeOffset?>(instant, tz), Sql.Value<TimeSpan?>(duration, interval)),
            Sql.Row(Sql.Literal(3), Sql.Literal<DateTimeOffset?>(zero, tz), Sql.Literal<TimeSpan?>(TimeSpan.Zero, interval)));
        var cte = Sql.Cte("times", Sql.Select(table.Column("c1", SqlTypes.Int32).As("ordinal"),
            table.Column("c2", tz).As("stamp"), table.Column("c3", interval).As("duration")).From(table));
        var source = cte.As("t");
        var order = source.Column("ordinal", SqlTypes.Int32).Asc();
        var stamps = await Sql.Select(source.Column("stamp", tz)).From(source).With(cte).OrderBy(order).ToListAsync(session);
        var durations = await Sql.Select(source.Column("duration", interval)).From(source).With(cte).OrderBy(order).ToListAsync(session);
        if (stamps.Count != 3 || stamps[0].HasValue || stamps[1]?.EqualsExact(instant) != true || stamps[2]?.EqualsExact(zero) != true ||
            !durations.SequenceEqual(new TimeSpan?[] { null, duration, TimeSpan.Zero }))
            throw new Exception("Temporal VALUES changed the UTC instant, signed elapsed microseconds, zero or SQL NULL.");

        ScalarTests.Reject("KORM-DIALECT-001", () =>
            SqlRenderer.Render(Sql.Select(Sql.Literal(DateTimeOffset.UnixEpoch, SqlTypes.TimestampTz)), services.Profile));

        var literals = Sql.Values(Sql.Row(Sql.Literal<DateTimeOffset?>(instant, tz), Sql.Literal<TimeSpan?>(TimeSpan.Zero, interval)),
            Sql.Row(Sql.Literal<DateTimeOffset?>(zero, tz), Sql.Literal<TimeSpan?>(duration, interval)));
        var query = Sql.Select(literals.Column("c1", tz), literals.Column("c2", interval)).From(literals);
        await using var command = connection.CreateCommand();
        command.CommandText = SqlRenderer.Render(query, services.Profile).Sql;
        await using var rows = await command.ExecuteReaderAsync();
        var schema = rows.GetColumnSchema();
        if (((MySqlDbColumn)schema[0]).ProviderType != MySqlDbType.DateTime || ((MySqlDbColumn)schema[1]).ProviderType != MySqlDbType.Int64)
            throw new Exception("Literal UTC and elapsed VALUES require DATETIME and signed BIGINT columns.");
    }

    private static async Task Faceted(OrmSession session, MySqlConnection connection, SqlProfile profile)
    {
        var stamp = SqlTypes.Define<DateTime?>(new(new("timestamptz"), typeof(DateTime?), SqlNullability.Nullable, new(Precision: 3)));
        var offset = SqlTypes.Define<DateTimeOffset?>(SqlTypes.NullableTimestampTz.Descriptor with { Facets = new(Precision: 3) });
        var interval = SqlTypes.Define<TimeSpan?>(SqlTypes.NullableDayToSecond.Descriptor with { Facets = new(Precision: 0) });
        var instant = new DateTimeOffset(2024, 2, 29, 12, 34, 56, 123, TimeSpan.Zero);
        var seconds = TimeSpan.FromSeconds(-86401);
        var table = Sql.Values(
            Sql.Row(Sql.Literal(1), Sql.Value<DateTime?>(null, stamp), Sql.Value<DateTimeOffset?>(null, offset), Sql.Value<TimeSpan?>(null, interval)),
            Sql.Row(Sql.Literal(2), Sql.Value<DateTime?>(instant.UtcDateTime, stamp), Sql.Literal<DateTimeOffset?>(instant, offset), Sql.Literal<TimeSpan?>(seconds, interval)));
        var order = table.Column("c1", SqlTypes.Int32).Asc();
        var stamps = await Sql.Select(table.Column("c2", stamp)).From(table).OrderBy(order).ToListAsync(session);
        var offsets = await Sql.Select(table.Column("c3", offset)).From(table).OrderBy(order).ToListAsync(session);
        var durations = await Sql.Select(table.Column("c4", interval)).From(table).OrderBy(order).ToListAsync(session);
        if (stamps.Count != 2 || stamps[0] is not null || stamps[1]?.Kind != DateTimeKind.Utc || stamps[1] != instant.UtcDateTime ||
            offsets.Count != 2 || offsets[0] is not null || offsets[1]?.EqualsExact(instant) != true || !durations.SequenceEqual(new TimeSpan?[] { null, seconds }))
            throw new Exception("Faceted VALUES changed UTC DateTime/DateTimeOffset, whole-second duration or leading SQL NULL.");
        ScalarTests.Reject("KORM-BIND-005", () => Sql.Literal<DateTimeOffset?>(instant.AddMicroseconds(1), offset));
        ScalarTests.Reject("KORM-BIND-005", () => Sql.Value<TimeSpan?>(seconds.Add(TimeSpan.FromMilliseconds(1)), interval));

        var literals = Sql.Values(Sql.Row(Sql.Literal<DateTimeOffset?>(instant, offset), Sql.Literal<TimeSpan?>(seconds, interval)));
        var query = Sql.Select(literals.Column("c1", offset).As("stamp"), literals.Column("c2", interval).As("elapsed")).From(literals);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "CREATE TEMPORARY TABLE korda_values_facets AS " + SqlRenderer.Render(query, profile).Sql;
        await cmd.ExecuteNonQueryAsync();
        try
        {
            cmd.CommandText = "SHOW COLUMNS FROM korda_values_facets";
            await using var rows = await cmd.ExecuteReaderAsync();
            if (!await rows.ReadAsync() || rows.GetString(0) != "stamp" || rows.GetString(1) != "datetime(3)" ||
                !await rows.ReadAsync() || rows.GetString(0) != "elapsed" || rows.GetString(1) is not ("bigint" or "bigint(20)"))
                throw new Exception("The physical VALUES columns must retain DATETIME(3) and signed BIGINT.");
        }
        finally
        {
            cmd.CommandText = "DROP TEMPORARY TABLE korda_values_facets";
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
