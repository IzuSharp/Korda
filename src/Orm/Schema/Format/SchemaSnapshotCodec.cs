using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Korda.Orm.Schema;

/// <summary>Strict version-one reader, canonical writer and content fingerprint.</summary>
public static class SchemaSnapshotCodec
{
    /// <summary>Reads a schema from UTF-8 JSON, returning safe diagnostics on invalid input.</summary>
    public static SchemaReadResult Read(ReadOnlySpan<byte> utf8)
    {
        try
        {
            using var document = JsonDocument.Parse(utf8.ToArray(), new JsonDocumentOptions { MaxDepth = 64 });
            var snapshot = SchemaReader.ReadSnapshot(new WireValue(document.RootElement, ""));
            return SchemaNormalizer.Result(snapshot, UnresolvedTypePolicy.Record);
        }
        catch (WireError error) { return Malformed(error.Pointer); }
        catch (JsonException) { return Malformed(""); }
    }

    private static SchemaReadResult Malformed(string pointer) =>
        new(null, ImmutableArray.Create(new SchemaDiagnostic("ORMSCHEMA001", SchemaDiagnosticSeverity.Error,
            "Invalid schema JSON field.", pointer)));

    /// <summary>Validates and writes canonical, indented UTF-8 with one trailing LF.</summary>
    public static byte[] Write(SchemaSnapshot snapshot)
    {
        var result = SchemaNormalizer.Result(snapshot, UnresolvedTypePolicy.Record);
        if (result.Snapshot is null) throw new SchemaValidationException(result.Diagnostics);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
            SchemaWriter.Write(writer, result.Snapshot);
        stream.WriteByte(10);
        return stream.ToArray();
    }

    /// <summary>Computes the lowercase SHA-256 of exactly the canonical bytes.</summary>
    public static string Fingerprint(SchemaSnapshot snapshot) => Digest(Write(snapshot));

    internal static string Digest(byte[] bytes)
    {
        using var sha = SHA256.Create();
        var hash = new StringBuilder(64);
        foreach (byte b in sha.ComputeHash(bytes)) hash.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return hash.ToString();
    }
}
