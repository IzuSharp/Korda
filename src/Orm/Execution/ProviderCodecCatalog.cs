using System.Collections.Immutable;

namespace Korda.Orm.Execution;

/// <summary>An immutable set of typed input and result codecs.</summary>
public sealed class ProviderCodecCatalog
{
    internal ImmutableDictionary<SqlTypeId, ImmutableArray<ProviderWriteEntry>> Writes { get; }
    internal ImmutableDictionary<ProviderReadKey, ImmutableArray<ProviderReadEntry>> Reads { get; }

    internal ProviderCodecCatalog(ImmutableDictionary<SqlTypeId, ImmutableArray<ProviderWriteEntry>> writes,
        ImmutableDictionary<ProviderReadKey, ImmutableArray<ProviderReadEntry>> reads)
        => (Writes, Reads) = (writes, reads);

    internal IProviderWriteCodec<T> GetWrite<T>(SqlTypeId id)
    {
        foreach (var entry in Writes.GetValueOrDefault(id, []))
            if (entry is IWriteEntry<T> typed) return typed.Codec;
        throw MissingWrite();
    }

    internal IProviderReadCodec<T> GetRead<T>(SqlTypeId id, string? conversionId)
    {
        foreach (var entry in Reads.GetValueOrDefault(new(id, conversionId), []))
            if (entry is IReadEntry<T> typed) return typed.Codec;
        throw MissingRead();
    }

    internal ProviderWriteEntry GetWrite(SqlTypeDescriptor type)
    {
        foreach (var entry in Writes.GetValueOrDefault(type.Id, []))
            if (entry.ClrType == type.RuntimeClrType) return entry;
        throw MissingWrite();
    }

    internal ProviderReadEntry GetRead(ResultColumn column, RowMember member)
    {
        var key = new ProviderReadKey(column.Type.Id, EffectiveConversion(column, member));
        foreach (var entry in Reads.GetValueOrDefault(key, []))
            if (entry.ClrType == member.ClrType) return entry;
        throw Mismatch(column.Alias, column.Ordinal);
    }

    internal static string? EffectiveConversion(ResultColumn column, RowMember member)
    {
        if (column.ConversionId is not null && member.ConversionId is not null && column.ConversionId != member.ConversionId)
            throw Mismatch(column.Alias, column.Ordinal);
        return column.ConversionId ?? member.ConversionId;
    }

    internal static KordaOrmException Mismatch(string alias, int ordinal) =>
        new("KORM-MAP-002", "Bind", $"Result member '{alias}' at ordinal {ordinal} does not match the declared shape.")
        { ColumnAlias = alias, ColumnOrdinal = ordinal };

    internal static KordaOrmException MissingRead() =>
        new("KORM-MAP-002", "Bind", "No closed read codec matches the declared result type and conversion.");

    private static KordaOrmException MissingWrite() =>
        new("KORM-BIND-005", "Bind", "No closed write codec matches the declared parameter type.");
}
