using Korda.Orm;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Advanced(NpgsqlConnection conn, PostgreSqlServices services)
    {
        await RoundTrip(conn, services, SqlTypes.OffsetTime, new SqlOffsetTime(86_400_000_000_000L, -3599));
        await RoundTrip(conn, services, SqlTypes.OffsetTime, new SqlOffsetTime(45296123456000L, 10801));
        await RoundTrip(conn, services, SqlTypes.NullableOffsetTime, null);
        await using (var insert = conn.CreateCommand())
        {
            var time = new SqlOffsetTime(86_400_000_000_000L, -3599);
            insert.CommandText = "INSERT INTO offset_sample VALUES($1) RETURNING value, value::text";
            var occurrence = new ParameterOccurrence(default, -1, 0, "", SqlTypes.OffsetTime.Descriptor);
            foreach (var invalid in new[] { new SqlOffsetTime(1, 0), new SqlOffsetTime(0, 57600) })
            {
                try { services.ValidateValue(SqlTypes.OffsetTime, invalid, occurrence); throw new Exception("Invalid timetz accepted"); }
                catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
            }
            insert.Parameters.Add(services.Parameters.Create(insert, SqlTypes.OffsetTime, time, occurrence));
            await using var rows = await insert.ExecuteReaderAsync();
            Check(await rows.ReadAsync());
            Check(services.BindReader<SqlOffsetTime>(SqlTypes.OffsetTime.Descriptor)(rows,0) == time);
            Check(rows.GetString(1) == "24:00:00-00:59:59");
        }
        await RoundTrip(conn, services, SqlTypes.TupleId, new SqlTupleId(uint.MaxValue, ushort.MaxValue));
        await RoundTrip(conn, services, SqlTypes.TupleId, new SqlTupleId(0,0));
        await RoundTrip(conn, services, SqlTypes.TupleId, new SqlTupleId(0x12345678,0x9abc));
        await using (var actual = conn.CreateCommand())
        {
            actual.CommandText = """
                SELECT s.ctid, s.ctid::text, p.ctid, interval '1 month', interval '2147483647 days'
                FROM offset_sample s LEFT JOIN parent_key p ON false
                """;
            await using var rows = await actual.ExecuteReaderAsync();
            Check(await rows.ReadAsync());
            var tid = services.BindReader<SqlTupleId>(SqlTypes.TupleId.Descriptor, "postgresql.tid.exact.v1")(rows,0);
            Check(rows.GetString(1) == $"({tid.BlockNumber},{tid.OffsetNumber})");
            Check(services.BindReader<SqlTupleId?>(SqlTypes.NullableTupleId.Descriptor)(rows,2) == null);
            var duration = services.BindReader<TimeSpan>(SqlTypes.DayToSecond.Descriptor);
            foreach (int ordinal in new[]{3,4})
            {
                try { duration(rows,ordinal); throw new Exception("Unrepresentable PostgreSQL interval accepted"); }
                catch (KordaOrmException error) when(error.Code == "KORM-TYPE-005") { }
            }
        }
        await RoundTrip(conn, services, SqlTypes.DayToSecond, TimeSpan.FromTicks(-TimeSpan.TicksPerDay - 123450));
        await RoundTrip(conn, services, AdvancedTypeCatalog.Json, JsonText.Parse("null"), (a, b) => a.ToString() == b.ToString());
        await RoundTrip(conn, services, AdvancedTypeCatalog.Jsonb, JsonbText.Parse("[42]"), (a, b) => a.ToString() == b.ToString());
        var array = AdvancedTypeCatalog.Array(SqlTypes.NullableInt32);
        await RoundTrip(conn, services, array.Type, SqlArray<int?>.Create(array.Element, [1, null, 5]),
            (a, b) => a.Count == b.Count && b[0] == 1 && b[1] == null && b[2] == 5);
        await RoundTrip(conn, services, AdvancedTypeCatalog.Int4Range.Type, SqlRange<int>.Empty, (a, b) => b.IsEmpty);
    }
}
