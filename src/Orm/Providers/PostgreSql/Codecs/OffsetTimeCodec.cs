using Npgsql;
using Npgsql.Internal;
using Npgsql.Internal.Postgres;

namespace Korda.Orm.PostgreSql;

// The pinned Npgsql 11 type-resolver API is explicitly versioned experimental.
// One closed binary mapping preserves PostgreSQL's end-of-day sentinel and second-resolution offsets.
#pragma warning disable NPG9001
/// <summary>Registers the lossless SQL offset-time mapping on an application-owned Npgsql data source.</summary>
public static class PostgreSqlDataSourceExtensions
{
    /// <summary>Enables binary PostgreSQL timetz parameters and results for <see cref="SqlOffsetTime"/>.</summary>
    public static NpgsqlSlimDataSourceBuilder EnableKordaOffsetTime(this NpgsqlSlimDataSourceBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddTypeInfoResolverFactory(new OffsetTimeResolverFactory());
        return builder;
    }

    /// <summary>Enables binary PostgreSQL timetz parameters and results for <see cref="SqlOffsetTime"/>.</summary>
    public static NpgsqlDataSourceBuilder EnableKordaOffsetTime(this NpgsqlDataSourceBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddTypeInfoResolverFactory(new OffsetTimeResolverFactory());
        return builder;
    }
}

internal sealed class OffsetTimeResolverFactory : PgTypeInfoResolverFactory
{
    public override IPgTypeInfoResolver CreateResolver() => new Resolver();
    public override IPgTypeInfoResolver? CreateArrayResolver() => null;

    private sealed class Resolver : IPgTypeInfoResolver
    {
        private readonly TypeInfoMappingCollection mappings = new();

        internal Resolver() => mappings.AddStructType<SqlOffsetTime>("pg_catalog.timetz",
            static (options, mapping, _) => mapping.CreateInfo(options, new OffsetTimeConverter()), MatchRequirement.All);

        public PgTypeInfo? GetTypeInfo(Type? type, DataTypeName? name, PgSerializerOptions options) =>
            mappings.Find(type, name, options);
    }

    // PostgreSQL timetz_send / timetz_recv transmit a signed int64 microsecond clock value
    // followed by a signed int32 count of seconds *west* of UTC, both in network byte order.
    private sealed class OffsetTimeConverter : PgBufferedConverter<SqlOffsetTime>
    {
        public override ConverterDescriptor GetDescriptor(in DescriptorContext context) =>
            ConverterDescriptor.Invariant with { BufferRequirements = BufferRequirements.CreateFixedSize(12) };

        public override SqlOffsetTime Read(PgReader reader)
        {
            if (reader.Current.Format != DataFormat.Binary || reader.CurrentRemaining != 12)
                throw new FormatException("Expected a twelve-byte binary PostgreSQL timetz.");
            long micros = reader.ReadInt64();
            int west = reader.ReadInt32();
            if (micros is < 0 or > 86_400_000_000L || west is <= -57_600 or >= 57_600)
                throw new FormatException("PostgreSQL timetz is outside the profile.");
            return new(micros * 1000, -west);
        }

        public override void Write(PgWriter writer, SqlOffsetTime value)
        {
            if (value.OffsetSeconds is <= -57_600 or >= 57_600 || value.NanosecondsOfDay % 1000 != 0)
                throw new ArgumentOutOfRangeException(nameof(value));
            writer.WriteInt64(value.NanosecondsOfDay / 1000);
            writer.WriteInt32(-value.OffsetSeconds);
        }
    }
}
#pragma warning restore NPG9001
