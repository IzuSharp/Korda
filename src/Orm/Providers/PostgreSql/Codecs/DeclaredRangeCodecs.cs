using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Execution;
using Npgsql;
using Npgsql.Internal;
using Npgsql.Internal.Postgres;
using NpgsqlTypes;

namespace Korda.Orm.PostgreSql;

#pragma warning disable NPG9001
/// <summary>A closed PostgreSQL user-defined range and its statically chosen subtype and native binary codec.</summary>
public sealed class PostgreSqlRangeMapping
{
    internal const string CodecId = "postgresql.range.registered-subtype.v1";
    internal string FullName { get; }
    private readonly Action<ProviderCodecCatalogBuilder> register;
    private readonly Action<TypeInfoMappingCollection> configure;

    private PostgreSqlRangeMapping(string name, Action<ProviderCodecCatalogBuilder> add, Action<TypeInfoMappingCollection> map)
        => (FullName, register, configure) = (name, add, map);

    /// <summary>Declares a user range over an exact built-in numeric, integer, date or timestamp subtype.</summary>
    public static PostgreSqlRangeMapping Create<T>(PostgresTypeDeclaration<NpgsqlRange<T>> range) where T : struct
    {
        ArgumentNullException.ThrowIfNull(range);
        var name = range.Name.Segments;
        var element = range.RangeElement;
        (string Subtype, string CanonicalRange, SqlTypeDescriptor Descriptor) store = element?.Id.Value switch
        {
            "int32" => ("int4", "int4range", SqlTypes.Int32.Descriptor),
            "int64" => ("int8", "int8range", SqlTypes.Int64.Descriptor),
            "decimal" => ("numeric", "numrange", SqlTypes.Decimal.Descriptor),
            "date" => ("date", "daterange", SqlTypes.Date.Descriptor),
            "timestamp" => ("timestamp", "tsrange", SqlTypes.Timestamp.Descriptor),
            "timestamptz" => ("timestamptz", "tstzrange", SqlTypes.TimestampTz.Descriptor),
            _ => throw Invalid()
        };
        if (range.Family != PostgresTypeFamily.Range || name.Length != 2 || range.CodecId != CodecId ||
            element != store.Descriptor || element.ClrType != typeof(T) || name.Any(segment => Encoding.UTF8.GetByteCount(segment) > 63) ||
            name[0] == "pg_catalog" && name[1] == store.CanonicalRange)
            throw Invalid();
        var driverName = DataTypeName.FromDisplayName(name[0] + "." + name[1]);
        if (driverName.Schema != name[0] || driverName.UnqualifiedName != name[1]) throw Invalid();
        string fullName = driverName.Value;
        var id = range.Type.Descriptor.Id;
        return new(fullName, AddCodecs, AddMapping);

        void AddCodecs(ProviderCodecCatalogBuilder builder)
        {
            void Add<TValue>(Func<TValue,NpgsqlRange<T>> encode, Func<NpgsqlRange<T>,TValue> decode)
            {
                var codec = new PgCodec<TValue,NpgsqlRange<T>?>(id.Value, default, [name[1]], value => encode(value),
                    value => decode(value!.Value), element.Id, wireSchema: name[0], validateInput: value => Check(encode(value)),
                    rangeSubtype: store.Subtype);
                builder.AddWrite<TValue>(id, codec).AddRead<TValue>(id, null, codec).AddRead<TValue>(id, CodecId, codec);
            }
            Add<NpgsqlRange<T>>(value => value, value => { Check(value); return value; });
            Add<NpgsqlRange<T>?>(value => value!.Value, value => { Check(value); return value; });
        }

        void AddMapping(TypeInfoMappingCollection mappings)
        {
            mappings.AddStructType<NpgsqlRange<T>>(fullName, (options, mapping, _) =>
            {
                var type = new DataTypeName(mapping.DataTypeName);
                if (options.GetDataTypeName(options.GetRangeSubtypeTypeId(type)).Value != "pg_catalog." + store.Subtype)
                    throw Invalid();
                var canonical = options.GetTypeInfo(typeof(NpgsqlRange<T>), new DataTypeName("pg_catalog." + store.CanonicalRange)) ??
                    throw Invalid();
                return mapping.CreateInfo(options, canonical.MakeConcreteForField().GetConverter(DataFormat.Binary));
            }, MatchRequirement.DataTypeName);
        }

        static void Check(NpgsqlRange<T> value)
        {
            if (!value.IsEmpty && ((!value.LowerBoundInfinite && !Exact(value.LowerBound)) ||
                (!value.UpperBoundInfinite && !Exact(value.UpperBound))))
                throw new KordaOrmException("KORM-BIND-005", "PostgreSqlRange", "The range endpoint cannot be stored exactly.");
        }
        static bool Exact(T value) => value switch
        {
            DateOnly date => date != DateOnly.MinValue && date != DateOnly.MaxValue,
            DateTime timestamp => timestamp.Kind == DateTimeKind.Unspecified && timestamp != DateTime.MinValue &&
                timestamp != DateTime.MaxValue && timestamp.Ticks % 10 == 0,
            DateTimeOffset instant => instant.Offset == TimeSpan.Zero && instant != DateTimeOffset.MinValue &&
                instant != DateTimeOffset.MaxValue && instant.Ticks % 10 == 0,
            _ => true
        };
    }

    /// <summary>Adds this named range and its nullable carrier to an application-owned ORM codec catalog.</summary>
    public ProviderCodecCatalogBuilder Register(ProviderCodecCatalogBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        register(builder);
        return builder;
    }

    internal void Configure(TypeInfoMappingCollection target) => configure(target);
    private static KordaOrmException Invalid() => new("KORM-TYPE-001", "PostgreSqlRange",
        "The named PostgreSQL range requires an exact schema, built-in subtype and closed range codec.");
}

/// <summary>Installs an explicit set of range mappings on the caller's data source.</summary>
public static class PostgreSqlRangeDataSourceExtensions
{
    /// <summary>Installs the complete named range mapping set for this slim data source.</summary>
    public static NpgsqlSlimDataSourceBuilder EnableKordaRanges(this NpgsqlSlimDataSourceBuilder builder, params PostgreSqlRangeMapping[] mappings)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.EnableRanges().AddTypeInfoResolverFactory(new ResolverFactory(mappings));
        return builder;
    }

    /// <summary>Installs the complete named range mapping set for this data source.</summary>
    public static NpgsqlDataSourceBuilder EnableKordaRanges(this NpgsqlDataSourceBuilder builder, params PostgreSqlRangeMapping[] mappings)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddTypeInfoResolverFactory(new ResolverFactory(mappings));
        return builder;
    }

    private sealed class ResolverFactory : PgTypeInfoResolverFactory
    {
        private readonly ImmutableArray<PostgreSqlRangeMapping> closed;
        internal ResolverFactory(PostgreSqlRangeMapping[] mappings)
        {
            ArgumentNullException.ThrowIfNull(mappings);
            closed = [.. mappings];
            if (closed.IsEmpty || closed.Any(mapping => mapping is null) ||
                closed.Select(mapping => mapping.FullName).Distinct(StringComparer.Ordinal).Count() != closed.Length)
                throw new ArgumentException("Expected a nonempty set of distinct range names.", nameof(mappings));
        }
        public override IPgTypeInfoResolver CreateResolver() => new Resolver(closed);
        public override IPgTypeInfoResolver? CreateArrayResolver() => null;
    }

    private sealed class Resolver : IPgTypeInfoResolver
    {
        private readonly TypeInfoMappingCollection mappings = new();
        internal Resolver(ImmutableArray<PostgreSqlRangeMapping> closed)
        {
            foreach (var mapping in closed) mapping.Configure(mappings);
        }
        public PgTypeInfo? GetTypeInfo(Type? type, DataTypeName? name, PgSerializerOptions options) => mappings.Find(type, name, options);
    }
}
#pragma warning restore NPG9001
