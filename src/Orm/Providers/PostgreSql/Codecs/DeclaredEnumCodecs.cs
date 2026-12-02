using System.Collections.Immutable;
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
        var segments = CheckName(map.Name);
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

    /// <summary>Maps a native PostgreSQL enum to one explicitly supplied set of case-sensitive string labels.</summary>
    public static ProviderCodecCatalogBuilder AddPostgreSqlEnumLabels(this ProviderCodecCatalogBuilder builder,
        PostgresTypeDeclaration<string> declaration, IEnumerable<string> labels)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(labels);
        if (declaration.Family != PostgresTypeFamily.Enum || declaration.CodecId != "postgresql.enum.text-labels.v1" ||
            declaration.Type.Descriptor.Facets != new TypeFacets()) throw InvalidName();
        var name = CheckName(declaration.Name);
        var inventory = ImmutableHashSet.CreateBuilder<string>(StringComparer.Ordinal);
        var utf8 = new UTF8Encoding(false, true);
        foreach (var label in labels)
        {
            if (label is null || label.Contains('\0') || !inventory.Add(label)) throw InvalidLabels();
            try { if (utf8.GetByteCount(label) > 63) throw InvalidLabels(); }
            catch (EncoderFallbackException) { throw InvalidLabels(); }
        }
        if (inventory.Count == 0) throw InvalidLabels();
        var frozen = inventory.ToImmutable();
        string Check(string value) => frozen.Contains(value) ? value :
            throw new KordaOrmException("KORM-TYPE-008", "PostgreSqlEnum", "The native enum label is outside the declared set.");
        var id = declaration.Type.Descriptor.Id;
        var codec = new PgCodec<string,string>(id.Value, default, [name[1]], Check, Check, wireSchema: name[0], nativeEnum: true);
        return builder.AddWrite<string>(id, codec).AddRead<string>(id, null, codec).AddRead<string>(id, declaration.CodecId, codec);
    }

    private static ImmutableArray<string> CheckName(SqlName qualified)
    {
        var segments = qualified.Segments;
        if (segments.Length != 2 || segments.Any(part => Encoding.UTF8.GetByteCount(part) > 63))
            throw InvalidName();

        // Npgsql's parameter API accepts a single display name. Reject ambiguous spellings before registration.
#pragma warning disable NPG9001
        var name = DataTypeName.FromDisplayName(segments[0] + "." + segments[1]);
        if (name.Schema != segments[0] || name.UnqualifiedName != segments[1]) throw InvalidName();
#pragma warning restore NPG9001

        return segments;
    }

    private static KordaOrmException InvalidLabels() => new("KORM-TYPE-001", "PostgreSqlEnum",
        "A PostgreSQL enum requires a nonempty set of unique, valid UTF-8 labels.");

    private static KordaOrmException InvalidName() =>
        new("KORM-TYPE-001", "PostgreSqlEnum", "The enum requires a PostgreSQL schema and type name that the driver can distinguish exactly.");
}
