using System.Net;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static class RegisteredNetworkChecks
{
    internal static async Task Verify(NpgsqlConnection connection)
    {
        var inet = Sql.PostgresType<ClientHost>(PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"),
            "postgresql.inet.registered-carrier.v1", value => value);
        var cidr = Sql.PostgresType<ClientPrefix>(PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"),
            "postgresql.cidr.registered-carrier.v1", value => value);
        var profile = PostgreSqlProfile.Create();
        var host = new ClientHost(new(IPAddress.Parse("192.0.2.19"), 24));
        var prefix = new ClientPrefix(IPNetwork.Parse("2001:db8::/64"));
        await using (var missing = OrmSession.Borrow(connection, profile, new PostgreSqlServices(profile, PostgreSqlServices.DefaultCodecs)))
        {
            Expect("KORM-BIND-005", () => RegisteredNetworkQueries.Host(() => host, missing));
            Expect("KORM-BIND-005", () => RegisteredNetworkQueries.Network(() => prefix, missing));
        }
        int writes = 0, reads = 0, captures = 0;
        var builder = new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs);
        builder.AddPostgreSqlInet(inet, value => { writes++; return value.Address; }, value => { reads++; return new(value); });
        builder.AddPostgreSqlCidr(cidr, value => { writes++; return value.Network; }, value => { reads++; return new(value); });
        var services = new PostgreSqlServices(profile, builder.Build());
        await using var session = OrmSession.Borrow(connection, profile, services);
        foreach (var value in new[] { host, new(new(IPAddress.Parse("2001:db8::a1"), 32)), new(new(IPAddress.Loopback, 0)) })
            if (RegisteredNetworkQueries.Host(() => { captures++; return value; }, session) != value ||
                RegisteredNetworkQueries.OptionalHost(value, session) != value)
                throw new InvalidDataException("A registered INET carrier lost its address, host bits or prefix.");
        foreach (var value in new[] { prefix, new(IPNetwork.Parse("192.0.2.0/24")), new(IPNetwork.Parse("::/0")) })
            if (RegisteredNetworkQueries.Network(() => { captures++; return value; }, session) != value ||
                RegisteredNetworkQueries.OptionalNetwork(value, session) != value)
                throw new InvalidDataException("A registered CIDR carrier lost its address family or prefix.");
        if (RegisteredNetworkQueries.OptionalHost(null, session) != null || RegisteredNetworkQueries.OptionalNetwork(null, session) != null ||
            captures != 6 || writes != 12 || reads != 12)
            throw new InvalidDataException($"Expected six captures and twelve conversions in each direction, received {captures}/{writes}/{reads}.");

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT '192.0.2.19/24'::inet, '2001:db8::/64'::cidr, NULL::inet, '192.0.2.19/24'::text";
        using var data = command.ExecuteReader();
        if (!data.Read() || services.BindRawReader<ClientHost>(data,0,new(0,"Host",typeof(ClientHost),false))(data,0) != host ||
            services.BindRawReader<ClientPrefix>(data,1,new(1,"Network",typeof(ClientPrefix),false))(data,1) != prefix ||
            services.BindRawDynamicReader(data,0)(data,0) is not DynamicCell<SqlInet?> { Value: { } observed } || observed != host.Address ||
            services.BindRawDynamicReader(data,2)(data,2) is not DynamicCell<SqlInet?> { Value: null })
            throw new InvalidDataException("The native or registered raw network reader changed its carrier.");
        var hostReader = services.BindReader<ClientHost>(inet.Type.Descriptor, inet.CodecId);
        Expect("KORM-MAP-002", () => hostReader(data,1));
        Expect("KORM-MAP-002", () => hostReader(data,3));
        var shadow = Sql.PostgresType<ClientHost>(PostgresTypeFamily.Inet, Sql.Name("shadow", "inet"),
            "postgresql.inet.registered-carrier.v1", value => value);
        Expect("KORM-TYPE-001", () => new ProviderCodecCatalogBuilder().AddPostgreSqlInet(shadow, value => value.Address, value => new(value)));
    }

    private static void Expect(string code, Action action)
    {
        try { action(); throw new InvalidDataException("Expected " + code); }
        catch (KordaOrmException error) when (error.Code == code) { }
    }
}
