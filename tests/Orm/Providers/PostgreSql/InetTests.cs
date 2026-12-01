using System.Net;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Inet(OrmSession session, NpgsqlConnection conn, PostgreSqlServices services)
    {
        var declaration = AdvancedTypeCatalog.Inet;
        var original = IPAddress.Parse("2001:db8::1234");
        var host = new SqlInet(original, 48);
        original.ScopeId = 8;
        host.Address.ScopeId = 9;
        foreach (var expected in new[] { default, host, new SqlInet(IPAddress.Parse("192.0.2.129"), 0),
            new SqlInet(IPAddress.Parse("192.0.2.129"), 32), new SqlInet(IPAddress.Parse("::ffff:192.0.2.129"), 128) })
        {
            var result = await Sql.Select(declaration.Value(expected).As("host")).SingleAsync(session);
            Check(result == expected && result.Address.Equals(expected.Address));
        }
        Check(host.Address.Equals(IPAddress.Parse("2001:db8::1234")));
        Check(default(SqlInet) == new SqlInet(IPAddress.Any, 0));
        foreach (var pair in new[] { (IPAddress.Any, (byte)33), (IPAddress.IPv6Any, (byte)129), (original, (byte)48) })
        {
            try { _ = new SqlInet(pair.Item1, pair.Item2); throw new Exception("Invalid inet prefix or scope admitted."); }
            catch (ArgumentException error) when (Equals(error.Data["KordaCode"], "KORM-TYPE-001")) { }
        }
        await RoundTrip(conn, services, declaration.Type.AsNullable(), (SqlInet?)null);
        await using var command = conn.CreateCommand();
        command.CommandText = "SELECT '2001:db8::abcd/32'::inet, NULL::inet, '2001:db8::/32'::cidr";
        await using var rows = await command.ExecuteReaderAsync();
        Check(await rows.ReadAsync() && rows.GetPostgresType(0).InternalName == "inet");
        var expectedHost = new SqlInet(IPAddress.Parse("2001:db8::abcd"), 32);
        var read = services.BindReader<SqlInet>(declaration.Type.Descriptor, declaration.CodecId);
        Check(read(rows, 0) == expectedHost);
        Check(services.BindRawReader<SqlInet>(rows, 0, new(0, "host", typeof(SqlInet), false))(rows, 0) == expectedHost);
        Check(services.BindRawDynamicReader(rows, 1)(rows, 1) is DynamicCell<SqlInet?> { Value: null });
        try { read(rows, 2); throw new Exception("A cidr wire value was accepted as inet."); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
    }
}
