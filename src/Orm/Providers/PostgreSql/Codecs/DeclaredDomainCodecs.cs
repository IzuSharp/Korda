using System.Data.Common;
using Korda.Orm.Execution;

namespace Korda.Orm.PostgreSql;

/// <summary>Registers closed PostgreSQL domain codecs over explicitly declared base-store codecs.</summary>
public static class PostgreSqlDomainCodecs
{
    /// <summary>Registers the supplied domain and carrier using its base type's closed codecs.</summary>
    /// <remarks>Fluent SQL casts bound parameters to the qualified domain. Caller-written SQL can specify its own
    /// domain casts. PostgreSQL returns the base OID in row metadata, so raw results have their base identity.</remarks>
    public static ProviderCodecCatalogBuilder AddPostgreSqlDomain<T>(this ProviderCodecCatalogBuilder builder,
        DomainType<T> domain, ProviderCodecCatalog? storeCodecs = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(domain);
        storeCodecs ??= PostgreSqlServices.DefaultCodecs;
        var store = domain.StoreType.Descriptor;
        var codec = new DomainCodec<T>(domain, storeCodecs.GetWrite<T>(store.Id), storeCodecs.GetRead<T>(store.Id, null));
        var id = domain.Type.Descriptor.Id;
        return builder.AddWrite<T>(id, codec).AddRead<T>(id, null, codec).AddRead<T>(id, "domain.base", codec);
    }

    private sealed class DomainCodec<T>(DomainType<T> domain, IProviderWriteCodec<T> write, IProviderReadCodec<T> read)
        : IProviderWriteCodec<T>, IProviderReadCodec<T>
    {
        public void ValidateType(SqlTypeDescriptor type)
        {
            var store = Store(type);
            write.ValidateType(store.Descriptor);
            read.ValidateType(store.Descriptor);
        }

        private SqlType<T> Store(SqlTypeDescriptor type)
        {
            if (type != domain.Type.Descriptor with { Nullability = type.Nullability }) throw Diagnostics.Conflict();
            var store = domain.StoreType;
            return type.Nullability == store.Descriptor.Nullability ? store :
                SqlTypes.Define(store.Descriptor with { Nullability = type.Nullability }, store);
        }

        public void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            if (type.Descriptor != occurrence.Type) throw Diagnostics.Conflict();
            // DomainType validates its frozen input at capture. Binding must not repeat the user's callback.
            var store = Store(type.Descriptor);
            write.ValidateValue(store, value, occurrence with { Type = store.Descriptor });
        }

        public DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            if (type.Descriptor != occurrence.Type) throw Diagnostics.Conflict();
            var store = Store(type.Descriptor);
            return write.Create(target, store, value, occurrence with { Type = store.Descriptor });
        }

        public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
        {
            var store = Store(expected.Type);
            read.ValidateColumn(reader, ordinal, expected with { Type = store.Descriptor, ConversionId = null },
                member with { ConversionId = null });
        }

        public Func<DbDataReader,int,T> Bind(SqlTypeDescriptor type)
        {
            var decode = read.Bind(Store(type).Descriptor);
            return (reader, ordinal) =>
            {
                var value = decode(reader, ordinal);
                return value is null ? value : domain.Validate(value);
            };
        }
    }
}
