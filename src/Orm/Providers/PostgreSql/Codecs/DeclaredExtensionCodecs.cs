using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Execution;
using Npgsql.Internal.Postgres;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

/// <summary>Registers closed PostgreSQL extension codecs at their declared installation schema.</summary>
public static class PostgreSqlExtensionCodecs
{
    /// <summary>Maps a qualified citext or ltree declaration using the corresponding native text codec.</summary>
    public static ProviderCodecCatalogBuilder AddPostgreSqlExtension(this ProviderCodecCatalogBuilder builder,
        PostgresTypeDeclaration<string> declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        var (wire, dbType) = declaration.Family switch
        {
            PostgresTypeFamily.Citext => ("citext", NpgsqlDbType.Citext),
            PostgresTypeFamily.Ltree => ("ltree", NpgsqlDbType.LTree),
            _ => throw Invalid()
        };
        return Add<string,string>(builder, declaration, wire, dbType, value => value, value => value);
    }

    /// <summary>Maps a qualified hstore declaration with an immutable dictionary and nullable text values.</summary>
    public static ProviderCodecCatalogBuilder AddPostgreSqlExtension(this ProviderCodecCatalogBuilder builder,
        PostgresTypeDeclaration<ImmutableDictionary<string,string?>> declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        if (declaration.Family != PostgresTypeFamily.Hstore) throw Invalid();
        return Add<ImmutableDictionary<string,string?>, Dictionary<string,string?>>(builder, declaration, "hstore", NpgsqlDbType.Hstore,
            value => value.ToDictionary(StringComparer.Ordinal), value => value.ToImmutableDictionary(StringComparer.Ordinal));
    }

    private static ProviderCodecCatalogBuilder Add<T,TStore>(ProviderCodecCatalogBuilder builder, PostgresTypeDeclaration<T> declaration,
        string wire, NpgsqlDbType dbType, Func<T,TStore> encode, Func<TStore,T> decode)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var segments = declaration.Name.Segments;
        if (segments.Length != 2 || segments[1] != wire || Encoding.UTF8.GetByteCount(segments[0]) > 63 ||
            declaration.CodecId != $"postgresql.qualified.{wire}.v1" || declaration.Type.Descriptor.Facets != new TypeFacets())
            throw Invalid();
#pragma warning disable NPG9001
        var driverName = DataTypeName.FromDisplayName(segments[0] + "." + wire);
        if (driverName.Schema != segments[0] || driverName.UnqualifiedName != wire) throw Invalid();
#pragma warning restore NPG9001
        var id = declaration.Type.Descriptor.Id;
        var codec = new PgCodec<T,TStore>(id.Value, dbType, [wire], encode, decode, wireSchema: segments[0], qualifiedExtension: true);
        if (!builder.UsesDefaultScalar<T>(PostgreSqlServices.DefaultCodecs, id))
            builder.AddWrite<T>(id, codec).AddRead<T>(id, null, codec);
        return builder.AddRead<T>(id, declaration.CodecId, codec);
    }

    private static KordaOrmException Invalid() => new("KORM-TYPE-001", "PostgreSqlExtension",
        "The SQL extension requires its exact qualified name, closed carrier and codec identity.");
}
