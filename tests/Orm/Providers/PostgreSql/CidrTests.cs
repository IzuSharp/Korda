using System.Net;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Cidr(OrmSession session, NpgsqlConnection connection, PostgreSqlServices services)
    {
        var cidr = AdvancedTypeCatalog.Cidr;
        foreach (var value in new[] { "0.0.0.0/0", "192.0.2.7/32", "2001:db8::/47", "2001:db8::1/128" })
        {
            var expected = IPNetwork.Parse(value);
            var column = Sql.Select(cidr.Value(expected).As("prefix")).AsTable("networks");
            Check(await Sql.Select(column.Column("prefix", cidr.Type)).From(column).SingleAsync(session) == expected);
        }
        var ip = IPAddress.Parse("2001:db8::");
        var captured = Sql.Select(cidr.Value(new IPNetwork(ip, 32)));
        ip.ScopeId = 7;
        Check(await captured.SingleAsync(session) == IPNetwork.Parse("2001:db8::/32"));
        try
        {
            cidr.Value(new IPNetwork(ip, 32));
            throw new Exception("Scoped IPv6 was silently accepted by the CIDR declaration.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }

        var slot = Sql.Param("network", cidr.Type);
        var network = IPNetwork.Parse("198.51.100.0/24");
        Check(await SqlRenderer.RenderAndBind(Sql.Select(cidr.Value(slot)), services.Profile, ParameterValues.Empty.With(slot, network)).SingleAsync(session) == network);
        await RoundTrip(connection, services, cidr.Type.AsNullable(), (IPNetwork?)null);
        var unknown = Sql.PostgresType<IPNetwork>(PostgresTypeFamily.Cidr, cidr.Name, "unregistered.cidr", v => v);
        try
        {
            await SqlRenderer.RenderAndBind(Sql.Select(unknown.Value(slot)), services.Profile, ParameterValues.Empty.With(slot, network)).SingleAsync(session);
            throw new Exception("An undeclared CIDR reader was selected.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }

        Check((await Sql.Select(AdvancedTypeCatalog.Int4Range.Value(SqlRange<int>.Empty)).SingleAsync(session)).IsEmpty);
        var upper = await session.QuerySingleAsync<SqlRange<long>>("SELECT int8range(NULL, 8589934592, '()')");
        Check(upper.Lower.IsInfinite && upper.Upper.Value == 8589934592L && !upper.Upper.IsInclusive);
        Check(await session.QuerySingleAsync<SqlRange<int>?>("SELECT NULL::int4range") is null);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT '192.0.2.0/24'::cidr, '192.0.2.7/24'::inet, NULL::cidr, 'empty'::int4range, '(,)'::int8range";
        await using var rows = await command.ExecuteReaderAsync();
        Check(await rows.ReadAsync() && rows.GetPostgresType(0).InternalName == "cidr");
        var readCidr = services.BindReader<IPNetwork>(cidr.Type.Descriptor, cidr.CodecId);
        var expectedNetwork = IPNetwork.Parse("192.0.2.0/24");
        Check(readCidr(rows, 0) == expectedNetwork);
        Check(services.BindRawReader<IPNetwork>(rows, 0, new(0, "network", typeof(IPNetwork), false))(rows, 0) == expectedNetwork);
        Check(services.BindRawDynamicReader(rows, 0)(rows, 0) is DynamicCell<IPNetwork?> cell && cell.Value == expectedNetwork);
        try { readCidr(rows, 1); throw new Exception("An inet value was accepted as cidr."); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        Check(services.BindReader<IPNetwork?>(cidr.Type.AsNullable().Descriptor, cidr.CodecId)(rows, 2) == null);
        var int4 = AdvancedTypeCatalog.Int4Range;
        var int8 = AdvancedTypeCatalog.Int8Range;
        Check(services.BindRawDynamicReader(rows, 3)(rows, 3) is DynamicCell<SqlRange<int>?> { Value: { IsEmpty: true } });
        try
        {
            services.BindRawReader<SqlRange<long>>(rows, 3, new(0, "wrong", typeof(SqlRange<long>), false));
            throw new Exception("The int4range wire type was accepted as int8range.");
        }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        Check(services.BindReader<SqlRange<int>>(int4.Type.Descriptor, int4.CodecId)(rows, 3).IsEmpty);
        var range = services.BindReader<SqlRange<long>>(int8.Type.Descriptor, int8.CodecId)(rows, 4);
        Check(range.Lower.IsInfinite && range.Upper.IsInfinite);
    }
}
