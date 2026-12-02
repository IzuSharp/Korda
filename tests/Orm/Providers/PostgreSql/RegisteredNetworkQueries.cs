using Korda.Orm;
using Korda.Orm.Execution;

internal static class RegisteredNetworkQueries
{
    internal static ClientHost Host(Func<ClientHost> capture, OrmSession session) =>
        Sql.Select(Sql.PostgresType<ClientHost>(PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"),
            "postgresql.inet.registered-carrier.v1", host => host).Value(capture())).Single(session);

    internal static ClientHost? OptionalHost(ClientHost? value, OrmSession session) =>
        Sql.Select(Sql.PostgresType<ClientHost?>(PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"),
            "postgresql.inet.registered-carrier.v1", host => host, SqlNullability.Nullable).Value(value)).Single(session);

    internal static ClientPrefix Network(Func<ClientPrefix> capture, OrmSession session) =>
        Sql.Select(Sql.PostgresType<ClientPrefix>(PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"),
            "postgresql.cidr.registered-carrier.v1", network => network).Value(capture())).Single(session);

    internal static ClientPrefix? OptionalNetwork(ClientPrefix? value, OrmSession session) =>
        Sql.Select(Sql.PostgresType<ClientPrefix?>(PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"),
            "postgresql.cidr.registered-carrier.v1", network => network, SqlNullability.Nullable).Value(value)).Single(session);
}
