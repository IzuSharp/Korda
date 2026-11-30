using Korda.Orm;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Scalar(NpgsqlConnection conn, PostgreSqlServices services)
    {
        await RoundTrip(conn, services, SqlTypes.Int64, long.MinValue);
        await RoundTrip(conn, services, SqlTypes.Int64, long.MaxValue);
        await RoundTrip(conn, services, SqlTypes.NullableInt64, null);
        await RoundTrip(conn, services, SqlTypes.Text, "O'Brien\\quote");
        await RoundTrip(conn, services, SqlTypes.Binary, new byte[] { 255, 0, 2 }, (a, b) => a.SequenceEqual(b));
        var fixedPoint = SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Facets = new(Precision:5, Scale:2) });
        await RoundTrip(conn, services, fixedPoint, 999.99m);
        void Reject<T>(SqlType<T> type, T value)
        {
            try { services.ValidateValue(type, value, new(default,-1,0,"",type.Descriptor)); throw new Exception("Invalid facet accepted"); }
            catch (KordaOrmException e) when (e.Code == "KORM-BIND-005") { }
        }
        Reject(fixedPoint, 1000m);
        Reject(fixedPoint, 1.001m);
        Reject(SqlTypes.Timestamp, DateTime.UnixEpoch);
        Reject(SqlTypes.Timestamp, new DateTime(2024,1,1).AddTicks(1));
        Reject(SqlTypes.DayToSecond, TimeSpan.FromTicks(1));
        Reject(SqlTypes.Text, "a\0b");
        await RoundTrip(conn, services, SqlTypes.Timestamp, new DateTime(2024, 1, 2).AddTicks(1234560));
        await RoundTrip(conn, services, SqlTypes.TimestampTz, new DateTimeOffset(2024, 1, 2, 12, 32, 1, TimeSpan.Zero).AddTicks(1234560));
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 32767::smallint,(-32768)::smallint,2147483647::int,NULL::int,1::bigint";
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            Check(await reader.ReadAsync());
            try { services.BindRawReader<long>(reader, 0, new(0, "value", typeof(long), false)); throw new Exception("Wrong native source accepted at Raw bind"); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
            try { services.BindReader<long>(SqlTypes.NullableInt64.Descriptor); throw new Exception("Wrong closed source accepted"); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
            var shortCast = services.BindReader<short>(SqlTypes.Int16.Descriptor, "cast.int16.checked");
            Check(shortCast(reader, 0) == short.MaxValue && shortCast(reader, 1) == short.MinValue);
            Check(services.BindReader<int>(SqlTypes.Int32.Descriptor, "cast.int32.checked")(reader, 2) == int.MaxValue);
            Check(services.BindReader<int?>(SqlTypes.NullableInt32.Descriptor, "cast.int32.checked")(reader, 3) == null);
            try { shortCast(reader, 4); throw new Exception("Wrong wire type accepted"); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        }
        foreach (var sql in new[]{"SELECT 32768::smallint", "SELECT (-32769)::smallint", "SELECT 2147483648::integer"})
        {
            cmd.CommandText = sql;
            try { await cmd.ExecuteScalarAsync(); throw new Exception("Overflow missing"); }
            catch (PostgresException error) when (error.SqlState == "22003") { }
        }
    }
}
