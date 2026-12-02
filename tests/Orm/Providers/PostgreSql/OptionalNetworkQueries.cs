using System.Net;
using Korda.Orm;
using Korda.Orm.Execution;

internal static class OptionalNetworks
{
    internal static SqlInet? Host(Func<SqlInet?> read, OrmSession session) =>
        Sql.Select(Sql.PostgresType<SqlInet?>(PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"),
            "postgresql.inet.exact.v1", value => value, SqlNullability.Nullable).Value(read())).Single(session);

    internal static IPNetwork? Network(Func<IPNetwork?> read, OrmSession session) =>
        Sql.Select(Sql.PostgresType<IPNetwork?>(PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"),
            "postgresql.cidr.exact.v1", value => value, SqlNullability.Nullable).Value(read())).Single(session);
}
