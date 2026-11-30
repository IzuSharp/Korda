using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

namespace Korda.Orm.Schema;

/// <summary>The five declarative fields of one version-one compiled schema attribute.</summary>
public sealed record SchemaMetadataChunk(string SchemaId, string CanonicalHash, int ChunkIndex, int ChunkCount,
    string CanonicalJsonChunk);

/// <summary>Encodes and validates an assembly-local schema attribute group.</summary>
public static class SchemaMetadata
{
    private const int Limit = 16384;

    /// <summary>Creates the compiler metadata for one owned snapshot from its canonical bytes.</summary>
    public static ImmutableArray<SchemaMetadataChunk> Create(SchemaSnapshot snapshot)
    {
        byte[] bytes = SchemaSnapshotCodec.Write(snapshot);
        string hash = SchemaSnapshotCodec.Digest(bytes);
        string id = "korda-schema-v1:" + snapshot.Generation.Namespace;
        var parts = Split(SchemaIdentity.Utf8.GetString(bytes)).ToArray();
        return parts.Select((part, index) => new SchemaMetadataChunk(id, hash, index, parts.Length, part)).ToImmutableArray();
    }

    internal static IEnumerable<string> Split(string text)
    {
        for (int position = 0; position < text.Length;)
        {
            int length = Math.Min(Limit, text.Length - position);
            if (char.IsHighSurrogate(text[position + length - 1])) length--;
            yield return text.Substring(position, length);
            position += length;
        }
    }

    /// <summary>Verifies one defining assembly's group including index uniqueness, content hash and canonical bytes.</summary>
    public static SchemaReadResult Read(ImmutableArray<SchemaMetadataChunk> chunks)
    {
        if (chunks.IsDefaultOrEmpty || chunks[0] is not { } first || first.ChunkCount != chunks.Length) return Invalid();
        var parts = new string?[chunks.Length];
        long length = 0;
        foreach (var chunk in chunks)
        {
            if (chunk is null || chunk.ChunkCount != chunks.Length || chunk.ChunkIndex < 0 ||
                chunk.ChunkIndex >= chunks.Length || parts[chunk.ChunkIndex] != null || chunk.SchemaId != first.SchemaId ||
                chunk.CanonicalHash != first.CanonicalHash || string.IsNullOrEmpty(chunk.CanonicalJsonChunk) ||
                chunk.CanonicalJsonChunk.Length > Limit) return Invalid();
            try { SchemaIdentity.Utf8.GetByteCount(chunk.CanonicalJsonChunk); }
            catch (EncoderFallbackException) { return Invalid(); }
            parts[chunk.ChunkIndex] = chunk.CanonicalJsonChunk;
            length += chunk.CanonicalJsonChunk.Length;
            if (length > int.MaxValue) return Invalid();
        }
        var bytes = SchemaIdentity.Utf8.GetBytes(string.Concat(parts));
        if (SchemaSnapshotCodec.Digest(bytes) != first.CanonicalHash) return Invalid();
        var result = SchemaSnapshotCodec.Read(bytes);
        if (result.Snapshot is not { } snapshot || first.SchemaId != "korda-schema-v1:" + snapshot.Generation.Namespace ||
            !SchemaSnapshotCodec.Write(snapshot).SequenceEqual(bytes)) return Invalid();
        return result;
    }

    private static SchemaReadResult Invalid() => new(null, ImmutableArray.Create(new SchemaDiagnostic(
        "ORMPC007", SchemaDiagnosticSeverity.Error, "Invalid compiled schema metadata.", "")));
}
