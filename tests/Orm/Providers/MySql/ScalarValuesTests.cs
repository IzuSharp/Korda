using Korda.Orm;
using Korda.Orm.Execution;

internal static class ScalarValuesTests
{
    internal static async Task Run(OrmSession session)
    {
        // The structural SQL text of 42m contains no decimal point. Its VALUES
        // column still requires a decimal wire reader, including without UNION.
        if (await Read(42m, SqlTypes.Decimal) != 42m ||
            await Read(decimal.MaxValue, SqlTypes.Decimal) != decimal.MaxValue ||
            await Read(0.0000000000000000000000000001m, SqlTypes.Decimal) != 0.0000000000000000000000000001m)
            throw new Exception("A structural VALUES decimal lost its SQL type or exact value.");

        const string text = "雪'o";
        byte[] bytes = [0, 255, 0];
        var date = new DateOnly(2024, 2, 29);
        var time = new TimeOnly(12, 34, 56).Add(TimeSpan.FromMicroseconds(234567));
        var stamp = date.ToDateTime(time);
        if (await Read(text, SqlTypes.Text) != text || !(await Read(bytes, SqlTypes.Binary)).SequenceEqual(bytes) ||
            await Read(date, SqlTypes.Date) != date || await Read(time, SqlTypes.Time) != time ||
            await Read(stamp, SqlTypes.Timestamp) != stamp)
            throw new Exception("A structural VALUES column changed its text, bytes, date or microseconds.");

        async Task<T> Read<T>(T value, SqlType<T> type)
        {
            var table = Sql.Values(Sql.Row(Sql.Literal(value, type)));
            return await Sql.Select(table.Column("c1", type)).From(table).SingleAsync(session);
        }
    }
}
