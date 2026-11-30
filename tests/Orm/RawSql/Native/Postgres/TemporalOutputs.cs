using Korda.Orm;
using Korda.Orm.Execution;

internal static class TemporalOutputs
{
    internal static async Task Intervals(OrmSession session)
    {
        var name = "korda_interval_out_" + Guid.NewGuid().ToString("N");
        await session.ExecuteAsync($"""
            CREATE PROCEDURE {name}(INOUT amount interval, IN choice integer, OUT observed interval)
            LANGUAGE sql AS $$ SELECT amount + interval '1 microsecond', CASE choice
                WHEN 1 THEN NULL::interval WHEN 2 THEN interval '1 month'
                WHEN 3 THEN interval '10675200 days' ELSE interval '1 microsecond' END $$
            """);
        try
        {
            async Task<(TimeSpan?, T)> Call<T>(SqlType<T> type, TimeSpan? initial, int choice, string? expectedError = null)
            {
                var amount = new OutputValue<TimeSpan?>();
                var observed = new OutputValue<T>();
                try
                {
                    var args = RawParameters.Empty.WithInputOutput("amount", SqlTypes.NullableDayToSecond, initial, amount)
                        .With("choice", SqlTypes.Int32, choice).WithOutput("observed", type, observed);
                    await session.Procedure(name, args).ExecuteAsync(session);
                }
                catch (KordaOrmException error) when (expectedError != null && error.Code == expectedError)
                {
                    if (amount.IsAvailable || observed.IsAvailable)
                        throw new InvalidDataException("A failed PostgreSQL interval conversion published procedure outputs.");
                    return default;
                }
                if (expectedError != null) throw new InvalidDataException($"Expected {expectedError} from a PostgreSQL interval output.");
                return (amount.Value, observed.Value);
            }

            var micro = TimeSpan.FromTicks(10);
            if (await Call(SqlTypes.DayToSecond, -micro - micro, 0) != (-micro, micro))
                throw new InvalidDataException("PostgreSQL changed the interval INOUT or OUT microseconds.");
            if (await Call(SqlTypes.NullableDayToSecond, null, 1) != (null, null))
                throw new InvalidDataException("PostgreSQL changed a nullable interval INOUT or OUT.");
            await Call(SqlTypes.DayToSecond, null, 1, "KORM-MAP-003");
            await Call(SqlTypes.DayToSecond, null, 2, "KORM-MAP-002");
            await Call(SqlTypes.DayToSecond, null, 3, "KORM-MAP-002");
            var millis = SqlTypes.Define<TimeSpan>(SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: 3) });
            await Call(millis, null, 0, "KORM-MAP-002");
            var ticks = SqlTypes.Define<TimeSpan>(SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: 7) });
            await Call(ticks, null, 0, "KORM-DIALECT-001");
            await Call(SqlTypes.DayToSecond, TimeSpan.FromTicks(1), 0, "KORM-BIND-005");
        }
        finally { await session.ExecuteAsync($"DROP PROCEDURE {name}(interval, integer)"); }
    }

    internal static async Task Clocks(OrmSession session)
    {
        var clock = "korda_timetz_out_" + Guid.NewGuid().ToString("N");
        await session.ExecuteAsync($"""
            CREATE PROCEDURE {clock}(INOUT input_clock timetz, OUT end_clock timetz)
            LANGUAGE sql AS $$ SELECT input_clock, timetz '24:00:00+01:02:03' $$
            """);
        try
        {
            var original = new SqlOffsetTime(3_723_123_456_000L, -3723);
            var input = new OutputValue<SqlOffsetTime>();
            var end = new OutputValue<SqlOffsetTime>();
            var args = RawParameters.Empty.WithInputOutput("input_clock", SqlTypes.OffsetTime, original, input)
                .WithOutput("end_clock", SqlTypes.OffsetTime, end);
            await session.Procedure(clock, args).ExecuteAsync(session);
            if (input.Value != original || end.Value != new SqlOffsetTime(86_400_000_000_000L, 3723))
                throw new InvalidDataException("PostgreSQL timetz output lost the signed offset, microseconds, or 24:00 sentinel.");
        }
        finally { await session.ExecuteAsync($"DROP PROCEDURE {clock}(timetz)"); }
    }
}
