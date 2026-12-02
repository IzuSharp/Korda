using System.Net;
using System.Net.Sockets;
using Korda.Orm.Execution;
using Npgsql;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

/// <summary>Registers application value types for PostgreSQL's native INET and CIDR binary representations.</summary>
public static class PostgreSqlNetworkCodecs
{
    /// <summary>Maps the declared application value and its nullable form to a complete host address and prefix.</summary>
    public static ProviderCodecCatalogBuilder AddPostgreSqlInet<T>(this ProviderCodecCatalogBuilder builder,
        PostgresTypeDeclaration<T> declaration, Func<T,SqlInet> toNetwork, Func<SqlInet,T> fromNetwork) where T : struct
    {
        ArgumentNullException.ThrowIfNull(toNetwork);
        ArgumentNullException.ThrowIfNull(fromNetwork);
        return Register<T,NpgsqlInet>(builder, declaration, PostgresTypeFamily.Inet, NpgsqlDbType.Inet, "inet",
            value => { var host = toNetwork(value); return new(host.Address, host.PrefixLength); },
            value => fromNetwork(new(value.Address, value.Netmask)));
    }

    /// <summary>Maps the declared application value and its nullable form to a canonical IPv4 or IPv6 network.</summary>
    public static ProviderCodecCatalogBuilder AddPostgreSqlCidr<T>(this ProviderCodecCatalogBuilder builder,
        PostgresTypeDeclaration<T> declaration, Func<T,IPNetwork> toNetwork, Func<IPNetwork,T> fromNetwork) where T : struct
    {
        ArgumentNullException.ThrowIfNull(toNetwork);
        ArgumentNullException.ThrowIfNull(fromNetwork);
        return Register(builder, declaration, PostgresTypeFamily.Cidr, NpgsqlDbType.Cidr, "cidr",
            value => {
                var network = toNetwork(value);
                if (network.BaseAddress.AddressFamily == AddressFamily.InterNetworkV6 && network.BaseAddress.ScopeId != 0)
                    throw Diagnostics.Facet();
                return network;
            }, fromNetwork);
    }

    private static ProviderCodecCatalogBuilder Register<T,TStore>(ProviderCodecCatalogBuilder builder,
        PostgresTypeDeclaration<T> declaration, PostgresTypeFamily family, NpgsqlDbType store, string wire,
        Func<T,TStore> encode, Func<TStore,T> decode) where T : struct where TStore : struct
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(declaration);
        string conversion = "postgresql." + wire + ".registered-carrier.v1";
        if (declaration.Family != family || declaration.CodecId != conversion ||
            declaration.Name.Segments is not ["pg_catalog", var name] || name != wire ||
            declaration.Type.Descriptor.Facets != new TypeFacets() || declaration.Type.Descriptor.Nullability != SqlNullability.NonNull)
            throw new KordaOrmException("KORM-TYPE-001", "PostgreSqlNetwork", "The network registration requires its native type and exact carrier codec.");

        var id = declaration.Type.Descriptor.Id;
        Add<T>(value => encode(value), value => decode(value));
        Add<T?>(value => encode(value!.Value), value => decode(value));
        return builder;

        void Add<TValue>(Func<TValue,TStore> write, Func<TStore,TValue> read)
        {
            var codec = new PgCodec<TValue,TStore?>(id.Value, store, [wire], value => write(value),
                value => read(value!.Value), createOutput: static () => new NpgsqlParameter<TStore?>());
            builder.AddWrite<TValue>(id, codec).AddRead<TValue>(id, null, codec).AddRead<TValue>(id, conversion, codec);
        }
    }
}
