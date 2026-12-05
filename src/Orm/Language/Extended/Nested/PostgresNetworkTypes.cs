using System.Net;
using System.Net.Sockets;

namespace Korda.Orm;

internal static class PostgresNetworkTypes
{
    internal static PostgresTypeDeclaration<SqlInet> Inet { get; } = Sql.PostgresType<SqlInet>(
        PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"), "postgresql.inet.exact.v1", static host => host);

    internal static PostgresTypeDeclaration<IPNetwork> Cidr { get; } = Sql.PostgresType<IPNetwork>(
        PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"), "postgresql.cidr.exact.v1", CopyNetwork);

    internal static SqlType<SqlInet?> NullableInet { get; } = SqlTypes.Nullable(Inet.Type);
    internal static SqlType<IPNetwork?> NullableCidr { get; } = SqlTypes.Nullable(Cidr.Type);

    internal static string? Name(SqlTypeDescriptor type) =>
        type == Inet.Type.Descriptor || type == NullableInet.Descriptor ? "inet" :
        type == Cidr.Type.Descriptor || type == NullableCidr.Descriptor ? "cidr" : null;

    private static IPNetwork CopyNetwork(IPNetwork network)
    {
        var address = network.BaseAddress;
        if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
            throw new ArgumentException("A PostgreSQL network cannot carry an IPv6 scope ID.", nameof(network));
        return new IPNetwork(new IPAddress(address.GetAddressBytes()), network.PrefixLength);
    }
}
