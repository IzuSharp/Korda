using Korda.Orm;
using Korda.Orm.Execution;

internal static partial class Program
{
    private static async Task OffsetTimeAndLocator(OrmSession session)
    {
        var endOfDay = new SqlOffsetTime(86_400_000_000_000L, 0);
        var offsetDocument = Sql.Value(JsonText.Parse("""{"end":"24:00:00+00","west":"12:13:14.123456-01:02:03","midnight":"00:00:00+00"}"""));
        var west = new SqlOffsetTime(43_994_123_456_000L, -3_723);
        Check(await Sql.Select(Sql.JsonQuery(offsetDocument, Sql.Literal("$.end")).Returning(SqlTypes.OffsetTime)).SingleAsync(session) == endOfDay);
        Check(await Sql.Select(Sql.JsonValue(offsetDocument, Sql.Value("$.west", SqlTypes.Text))
            .Returning(SqlTypes.NullableOffsetTime)).SingleAsync(session) == west);
        Check(await Sql.Select(Sql.JsonValue(offsetDocument, Sql.Literal("$.midnight")).Returning(SqlTypes.OffsetTime)).SingleAsync(session) == new SqlOffsetTime(0, 0));
        Check(await Sql.Select(Sql.JsonQuery(offsetDocument, Sql.Value("$.missing", SqlTypes.Text))
            .Returning(SqlTypes.NullableOffsetTime).NullOnEmpty()).SingleAsync(session) is null);
        var microseconds = new SqlOffsetTime(3_723_123_456_000L, -3_723);
        var heap = Table.Define(new SqlName(["offset_sample"])).WithPostgresHeap();
        var clock = heap.Column("value", SqlTypes.OffsetTime);
        var locator = heap.RowId(SqlTypes.TupleId);

        var clockReturning = Sql.InsertInto(heap, clock).Values(Sql.OffsetTime("24:00Z"))
            .Returning(Sql.Project<SqlOffsetTime>(clock.As("clock")));
        Check(await clockReturning.SingleAsync(session) == endOfDay);
        var tidReturning = Sql.InsertInto(heap, clock).Values(Sql.OffsetTime(microseconds))
            .Returning(Sql.Project<SqlTupleId>(locator.As("position")));
        var tupleId = await tidReturning.SingleAsync(session);
        var sameRow = locator.Eq(Sql.Value(tupleId, SqlTypes.TupleId));
        Check(await Sql.Select(locator.As("position")).From(heap).Where(sameRow).SingleAsync(session) == tupleId);
        Check(await Sql.Select(clock.As("clock")).From(heap).Where(sameRow).SingleAsync(session) == microseconds);

        var milliseconds = SqlTypes.Define<SqlOffsetTime>(SqlTypes.OffsetTime.Descriptor with
            { Facets = new(Precision: 3) }, SqlTypes.OffsetTime);
        var rounded = Sql.Select(clock.Cast(milliseconds).As("clock")).From(heap).Where(sameRow);
        Check(await rounded.SingleAsync(session) == new SqlOffsetTime(3_723_123_000_000L, -3_723));
        Check(await Sql.Select(Sql.OffsetTime(endOfDay).Cast(milliseconds)).SingleAsync(session) == endOfDay);
        Check(await Sql.Select(Sql.OffsetTimeNullable((SqlOffsetTime?)null).Cast(SqlTypes.Nullable(milliseconds))).SingleAsync(session) is null);

        var tokyoNow = await Sql.Select(Sql.CurrentOffsetTime().As("tokyo_now")).SingleAsync(session);
        Check(tokyoNow.OffsetSeconds == 9 * 3600 && tokyoNow.NanosecondsOfDay is >= 0 and <= 86_400_000_000_000L &&
              tokyoNow.NanosecondsOfDay % 1000 == 0);
        Check(await Sql.Select(Sql.OffsetTimeNullable((SqlOffsetTime?)null).As("missing")).SingleAsync(session) is null);
        Check(await Sql.Select(Sql.Timezone(microseconds).As("offset_seconds")).SingleAsync(session) == -3_723);
        Check(await Sql.Select(Sql.TimezoneHour(microseconds).As("offset_hour")).SingleAsync(session) == -1);
        Check(await Sql.Select(Sql.TimezoneMinute(microseconds).As("offset_minute")).SingleAsync(session) == -2);
        Check(await Sql.Select(Sql.Extract(microseconds, SqlDatePart.Timezone).As("zone")).SingleAsync(session) == -3_723);
        Check(await Sql.Select(Sql.ExtractLarge(microseconds, SqlDatePart.Microsecond).As("fraction")).SingleAsync(session) == 3_123_456L);
    }
}
