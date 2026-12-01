using System.Net;
using System.Net.Sockets;

namespace Korda.Orm;

/// <summary>Provides closed neutral descriptors without installing any provider codec.</summary>
public static class AdvancedTypeCatalog
{
    /// <summary>Strict JSON text, independent of its database transport.</summary>
    public static SqlType<JsonText> Json { get; } = Sql.GetDataType<JsonText>();

    /// <summary>PostgreSQL JSONB intent backed by validated text.</summary>
    public static SqlType<JsonbText> Jsonb { get; } = Sql.GetDataType<JsonbText>();

    /// <summary>The complete host address and prefix of a PostgreSQL pg_catalog.inet value.</summary>
    public static PostgresTypeDeclaration<SqlInet> Inet { get; } = Sql.PostgresType<SqlInet>(
        PostgresTypeFamily.Inet, Sql.Name("pg_catalog", "inet"), "postgresql.inet.exact.v1", static host => host);

    /// <summary>The canonical network and prefix of a PostgreSQL pg_catalog.cidr value.</summary>
    public static PostgresTypeDeclaration<IPNetwork> Cidr { get; } = Sql.PostgresType<IPNetwork>(
        PostgresTypeFamily.Cidr, Sql.Name("pg_catalog", "cidr"), "postgresql.cidr.exact.v1", CopyNetwork);

    private static IPNetwork CopyNetwork(IPNetwork network)
    {
        var address = network.BaseAddress;
        if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
            throw new ArgumentException("A PostgreSQL network cannot carry an IPv6 scope ID.", nameof(network));
        return new IPNetwork(new IPAddress(address.GetAddressBytes()), network.PrefixLength);
    }

    /// <summary>The native PostgreSQL range over signed 32-bit integers.</summary>
    public static PostgresTypeDeclaration<SqlRange<int>> Int4Range { get; } = IntegerRange("int4range", SqlTypes.Int32);

    /// <summary>The native PostgreSQL range over signed 64-bit integers.</summary>
    public static PostgresTypeDeclaration<SqlRange<long>> Int8Range { get; } = IntegerRange("int8range", SqlTypes.Int64);

    /// <summary>The rank-one normalized sequence descriptor for a known element.</summary>
    public static SqlArrayType<SqlArray<T>,T> Array<T>(SqlType<T> element, int rank = 1)
    {
        if (rank != 1 || element.Descriptor.Id.Value == "array") throw AdvancedTypeValidator.Outside("array.rank");
        return Sql.ArrayType(element);
    }

    /// <summary>Attaches an explicit JSON graph snapshot to an application carrier.</summary>
    public static SqlType<T> JsonGraph<T>(JsonCodec<T> codec, SqlNullability nullability)
    {
        ArgumentNullException.ThrowIfNull(codec);
        return SqlTypes.Define<T>(new(new("json"), typeof(T), nullability, new()), codec.Snapshot);
    }

    /// <summary>Validates a value against its declared precision, SQL nullability and temporal kind.</summary>
    public static T Validate<T>(SqlType<T> type, T value, string path)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentException.ThrowIfNullOrEmpty(path);
        AdvancedTypeValidator.Exact(type, value, path);
        return value;
    }

    private static PostgresTypeDeclaration<SqlRange<T>> IntegerRange<T>(string name, SqlType<T> element) =>
        Sql.PostgresRange<SqlRange<T>,T>(Sql.Name("pg_catalog", name), element, $"pg.{name}",
            static value => { _ = value.IsEmpty; return value; });
}
