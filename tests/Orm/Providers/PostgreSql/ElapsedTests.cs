using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;

internal static partial class Program
{
    private static async Task Elapsed(OrmSession session)
    {
        var midnight = new DateTime(2024, 3, 1);
        var before = midnight.AddTicks(-10);
        Check(await Sql.Select(Sql.TimestampDiff(midnight, before).As("elapsed")).SingleAsync(session) == TimeSpan.FromTicks(10));
        Check(await Sql.Select(Sql.LocalDateTimeDiff(before, midnight).As("elapsed")).SingleAsync(session) == TimeSpan.FromTicks(-10));
        Check(await Sql.Select(Sql.LocalDateTimeDiff(before, before).As("elapsed")).SingleAsync(session) == TimeSpan.Zero);
        Check(await Sql.Select(Sql.TimestampDiffNullable((DateTime?)null, before).As("elapsed")).SingleAsync(session) is null);
        try
        {
            await Sql.Select(Sql.TimestampDiff(midnight.AddTicks(1), before).As("elapsed")).SingleAsync(session);
            throw new InvalidDataException("An unrepresentable timestamp reached the elapsed projection.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }

        Task<TimeSpan> Read(string sql, int? precision = 6)
        {
            var descriptor = SqlTypes.DayToSecond.Descriptor with { Facets = new(Precision: precision) };
            var shape = ResultShape.Flat([new(0, "elapsed", descriptor, "postgresql.interval-day-second.exact.v1")]);
            return SqlTemplates.Declare<TimeSpan>(sql, PostgreSqlProfile.Create(), [], shape)
                .Bind(ParameterValues.Empty).SingleAsync(session);
        }
        Check(await Read("SELECT interval '1 microsecond' AS elapsed", null) == TimeSpan.FromTicks(10));
        Check(await Read("SELECT interval '1 millisecond' AS elapsed", 3) == TimeSpan.FromMilliseconds(1));
        try
        {
            await Read("SELECT interval '1 microsecond' AS elapsed", 3);
            throw new InvalidDataException("An interval finer than the declared milliseconds was accepted.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        try
        {
            await Read("SELECT nonexistent_korda_interval() AS elapsed", 7);
            throw new InvalidDataException("A precision-7 PostgreSQL duration passed preflight.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001") { }

        try
        {
            await Read("SELECT 1::bigint AS elapsed");
            throw new InvalidDataException("A BIGINT satisfied the strict PostgreSQL interval shape.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }

        // PostgreSQL stores days and time independently. An oversized day component can cancel against time.
        const string limit = "make_interval(days => 10675200) - interval '76314522420 microseconds'";
        const long ticks = long.MaxValue / 10 * 10;
        Check((await Read($"SELECT {limit} AS elapsed")).Ticks == ticks);
        Check((await Read($"SELECT -({limit}) AS elapsed")).Ticks == -ticks);
        foreach (string sign in new[] { "", "-" })
        {
            try
            {
                await Read($"SELECT {sign}({limit} + interval '1 microsecond') AS elapsed");
                throw new InvalidDataException("An out-of-range PostgreSQL interval was accepted.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002" && error.InnerException is OverflowException) { }
        }
    }
}
