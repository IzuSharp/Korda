using Korda.Orm;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Scalar(NpgsqlConnection conn, PostgreSqlServices services)
    {
        await RoundTrip(conn, services, SqlTypes.Int64, long.MaxValue);
        await RoundTrip(conn, services, SqlTypes.NullableInt64, null);
        await RoundTrip(conn, services, SqlTypes.Text, "O'Brien\\quote");
        await RoundTrip(conn, services, SqlTypes.Binary, new byte[] { 255, 0, 2 }, (a, b) => a.SequenceEqual(b));
        await RoundTrip(conn, services, SqlTypes.Decimal, 999.99m);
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
        cmd.CommandText = "SELECT 32768::smallint";
        try { await cmd.ExecuteScalarAsync(); throw new Exception("Overflow missing"); }
        catch (PostgresException error) when (error.SqlState == "22003") { }
    }
}
