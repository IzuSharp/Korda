using System.Collections.Immutable;

namespace Korda.Orm.Execution;

/// <summary>Builds a closed provider codec catalog, optionally extending an existing catalog.</summary>
public sealed class ProviderCodecCatalogBuilder
{
    private readonly ImmutableDictionary<SqlTypeId, ImmutableArray<ProviderWriteEntry>>.Builder writes;
    private readonly ImmutableDictionary<ProviderReadKey, ImmutableArray<ProviderReadEntry>>.Builder reads;
    private bool built;

    /// <summary>Starts a builder with an immutable snapshot of its basis.</summary>
    public ProviderCodecCatalogBuilder(ProviderCodecCatalog? basis = null)
    {
        writes = basis?.Writes.ToBuilder() ?? ImmutableDictionary.CreateBuilder<SqlTypeId, ImmutableArray<ProviderWriteEntry>>();
        reads = basis?.Reads.ToBuilder() ?? ImmutableDictionary.CreateBuilder<ProviderReadKey, ImmutableArray<ProviderReadEntry>>();
    }

    /// <summary>Registers one input carrier for a SQL type.</summary>
    public ProviderCodecCatalogBuilder AddWrite<T>(SqlTypeId id, IProviderWriteCodec<T> codec)
    {
        Check(id, codec);
        var entries = writes.TryGetValue(id, out var bucket) ? bucket : [];
        if (entries.Any(entry => entry is IWriteEntry<T>)) throw Invalid("The write codec is already registered.");
        writes[id] = entries.Add(new WriteEntry<T>(codec));
        return this;
    }

    /// <summary>Registers one result carrier for a SQL type and optional conversion.</summary>
    public ProviderCodecCatalogBuilder AddRead<T>(SqlTypeId id, string? conversionId, IProviderReadCodec<T> codec)
    {
        Check(id, codec);
        if (conversionId is not null && string.IsNullOrWhiteSpace(conversionId))
            throw Invalid("An explicit result conversion must have an identifier.");
        var key = new ProviderReadKey(id, conversionId);
        var entries = reads.TryGetValue(key, out var bucket) ? bucket : [];
        if (entries.Any(entry => entry is IReadEntry<T>)) throw Invalid("The read codec is already registered.");
        reads[key] = entries.Add(new ReadEntry<T>(codec));
        return this;
    }

    internal bool UsesDefaultScalar<T>(ProviderCodecCatalog basis, SqlTypeId id)
    {
        var key = new ProviderReadKey(id, null);
        return writes.TryGetValue(id, out var output) && basis.Writes.TryGetValue(id, out var sourceOutput) &&
            reads.TryGetValue(key, out var input) && basis.Reads.TryGetValue(key, out var sourceInput) &&
            sourceOutput.Any(entry => entry is IWriteEntry<T> && output.Contains(entry)) &&
            sourceInput.Any(entry => entry is IReadEntry<T> && input.Contains(entry));
    }

    /// <summary>Consumes the builder and returns immutable lookup tables.</summary>
    public ProviderCodecCatalog Build()
    {
        CheckOpen();
        built = true;
        return new(writes.ToImmutable(), reads.ToImmutable());
    }

    private void Check(SqlTypeId id, object? codec)
    {
        CheckOpen();
        if (string.IsNullOrWhiteSpace(id.Value) || codec is null) throw Invalid("A SQL identifier and codec are required.");
    }

    private void CheckOpen()
    {
        if (built) throw Invalid("The provider codec catalog has already been built.");
    }

    private static InvalidOperationException Invalid(string message) =>
        new(message) { Data = { ["KordaCode"] = "KORM-TYPE-001" } };
}
