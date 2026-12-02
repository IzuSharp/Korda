using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;
using NpgsqlTypes;

internal static class DriverRangeChecks
{
    internal static void Verify(OrmSession session)
    {
        var january = new DateOnly(2026, 1, 1);
        var date = new NpgsqlRange<DateOnly>(january, false, january.AddDays(3), true);
        var canonical = new NpgsqlRange<DateOnly>(january.AddDays(1), true, january.AddDays(4), false);
        if (DriverRangeQueries.Date(date, session) != canonical || DriverRangeQueries.OptionalDate(null, session) != null ||
            DriverRangeQueries.DateContains(date, january, session) != 0 || DriverRangeQueries.DateContains(date, january.AddDays(2), session) != 1)
            throw new InvalidDataException("PostgreSQL did not retain the canonical discrete date bounds.");

        var amount = new NpgsqlRange<decimal>(1.000000000000000000001m, true, 2.75m, true);
        if (DriverRangeQueries.Numeric(amount, session) != amount || DriverRangeQueries.OptionalNumeric(null, session) != null ||
            DriverRangeQueries.NumericContains(amount, 1m, session) != 0 || DriverRangeQueries.NumericContains(amount, 2.75m, session) != 1)
            throw new InvalidDataException("The numeric range changed its endpoints, inclusion flags, or decimal precision.");

        var local = new DateTime(2026, 1, 1).AddTicks(30);
        var wall = new NpgsqlRange<DateTime>(local, false, false, default, false, true);
        if (DriverRangeQueries.Timestamp(wall, session) != wall || DriverRangeQueries.OptionalTimestamp(null, session) != null ||
            DriverRangeQueries.TimestampContains(wall, local, session) != 0 || DriverRangeQueries.TimestampContains(wall, local.AddTicks(10), session) != 1)
            throw new InvalidDataException("The local timestamp range or its unbounded upper endpoint changed.");

        var utc = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero).AddTicks(20);
        var instant = new NpgsqlRange<DateTimeOffset>(utc, true, utc.AddHours(1), false);
        if (DriverRangeQueries.Instant(instant, session) != instant || DriverRangeQueries.OptionalInstant(null, session) != null ||
            DriverRangeQueries.InstantContains(instant, utc, session) != 1 || DriverRangeQueries.InstantContains(instant, utc.AddHours(1), session) != 0)
            throw new InvalidDataException("The timestamp-with-time-zone range changed its instant or endpoints.");

        if (!DriverRangeQueries.Date(NpgsqlRange<DateOnly>.Empty, session).IsEmpty ||
            !DriverRangeQueries.Numeric(NpgsqlRange<decimal>.Empty, session).IsEmpty ||
            !DriverRangeQueries.Timestamp(NpgsqlRange<DateTime>.Empty, session).IsEmpty ||
            !DriverRangeQueries.Instant(NpgsqlRange<DateTimeOffset>.Empty, session).IsEmpty)
            throw new InvalidDataException("An empty range returned a SQL NULL or unbounded range.");
        Reject(() => DriverRangeQueries.Timestamp(new(local.AddTicks(1), true, local.AddSeconds(1), false), session));
        Reject(() => DriverRangeQueries.Instant(new(utc.ToOffset(TimeSpan.FromHours(2)), true, utc.AddHours(1), false), session));
    }

    internal static void VerifyRaw(NpgsqlConnection connection, PostgreSqlServices services)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT '[2026-01-01,2026-01-04)'::daterange, '[1.25,)'::numrange,
                   'empty'::tsrange, NULL::tstzrange, '[1,4)'::int4range
            """;
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) throw new InvalidDataException("Expected the physical range row.");
        var date = services.BindRawReader<NpgsqlRange<DateOnly>>(reader, 0, new(0, "day", typeof(NpgsqlRange<DateOnly>), false));
        if (date(reader, 0).LowerBound != new DateOnly(2026, 1, 1) ||
            services.BindRawDynamicReader(reader, 1)(reader, 1) is not DynamicCell<NpgsqlRange<decimal>?> { Value: { UpperBoundInfinite: true, LowerBound: 1.25m } } ||
            services.BindRawDynamicReader(reader, 2)(reader, 2) is not DynamicCell<NpgsqlRange<DateTime>?> { Value: { IsEmpty: true } } ||
            services.BindRawDynamicReader(reader, 3)(reader, 3) is not DynamicCell<NpgsqlRange<DateTimeOffset>?> { Value: null })
            throw new InvalidDataException("PostgreSQL range OIDs, empty flags or bound types changed in the raw row.");
        try { _ = date(reader, 4); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { return; }
        throw new InvalidDataException("An int4range physical result decoded as a daterange.");
    }

    private static void Reject<T>(Func<T> query)
    {
        try { _ = query(); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { return; }
        throw new InvalidDataException("An unrepresentable range bound was accepted.");
    }
}
