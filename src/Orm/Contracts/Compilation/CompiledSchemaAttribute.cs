namespace Korda.Orm;

/// <summary>One ordered chunk of a generated assembly's canonical schema snapshot.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
public sealed class CompiledSchemaAttribute : Attribute
{
    /// <summary>Constructs the metadata emitted for a single version-one schema chunk.</summary>
    public CompiledSchemaAttribute(string schemaId, string canonicalHash, int chunkIndex,
        int chunkCount, string canonicalJsonChunk)
    {
        SchemaId = schemaId;
        CanonicalHash = canonicalHash;
        ChunkIndex = chunkIndex;
        ChunkCount = chunkCount;
        CanonicalJsonChunk = canonicalJsonChunk;
    }

    /// <summary>The assembly-local schema identity.</summary>
    public string SchemaId { get; }
    /// <summary>The SHA-256 of the complete canonical UTF-8 schema bytes.</summary>
    public string CanonicalHash { get; }
    /// <summary>The zero-based index of this chunk.</summary>
    public int ChunkIndex { get; }
    /// <summary>The number of chunks in the complete snapshot.</summary>
    public int ChunkCount { get; }
    /// <summary>The original, uncompressed JSON text in this chunk.</summary>
    public string CanonicalJsonChunk { get; }
}
