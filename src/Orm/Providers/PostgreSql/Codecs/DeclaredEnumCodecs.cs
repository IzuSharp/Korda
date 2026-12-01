using System.Text;
using Korda.Orm.Execution;
using Npgsql.Internal.Postgres;

namespace Korda.Orm.PostgreSql;

/// <summary>Registers named PostgreSQL enum codecs in the caller's immutable provider catalog.</summary>
public static class PostgreSqlEnumCodecs
{
    /// <summary>Maps the exact native enum type and its nullable carrier using the supplied case-sensitive labels.</summary>
    public static ProviderCodecCatalogBuilder AddPostgreSqlEnum<TEnum>(this ProviderCodecCatalogBuilder builder,
        EnumMap<TEnum> map) where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(map);
        var segments = map.Name.Segments;
        if (segments.Length != 2 || segments.Any(part => Encoding.UTF8.GetByteCount(part) > 63))
            throw InvalidName();

        // Npgsql's parameter API accepts a single display name. Reject ambiguous spellings before registration.
#pragma warning disable NPG9001
        var name = DataTypeName.FromDisplayName(segments[0] + "." + segments[1]);
        if (name.Schema != segments[0] || name.UnqualifiedName != segments[1]) throw InvalidName();
#pragma warning restore NPG9001

        var id = map.Type.Descriptor.Id;
        Add<TEnum>(map.ToLabel, map.FromLabel);
        Add<TEnum?>(value => map.ToLabel(value!.Value), label => map.FromLabel(label));
        return builder;

        void Add<T>(Func<T,string> encode, Func<string,T> decode)
        {
            // Npgsql 11 AdoTypeInfoResolverFactory.GetEnumTypeInfo supports native enum OIDs with a string label.
            var codec = new PgCodec<T,string>(id.Value, default, [segments[1]], encode, decode,
                wireSchema: segments[0], nativeEnum: true);
            builder.AddWrite<T>(id, codec).AddRead<T>(id, null, codec).AddRead<T>(id, "enum.labels", codec);
        }
    }

    private static KordaOrmException InvalidName() =>
        new("KORM-TYPE-001", "PostgreSqlEnum", "The enum requires a PostgreSQL schema and type name that the driver can distinguish exactly.");
}
