using System.Buffers;
using System.Text.Json;

namespace Korda.Orm.Compiler.Catalog;

internal static class CoverageManifest
{
    // Each entry points at its full declaration in the corresponding family payload.
    // Keep all signatures, including service boundaries and pending implementations.
    internal static byte[] Write(IEnumerable<(string Family, byte[] Bytes)> families)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, NewLine = "\n" });
        writer.WriteStartObject();
        writer.WriteNumber("FormatVersion", 1);
        writer.WriteStartArray("Families");
        foreach (var (family, bytes) in families)
        {
            using var document = JsonDocument.Parse(bytes);
            writer.WriteStartObject();
            writer.WriteString("FamilyId", family);
            writer.WriteStartArray("Signatures");
            foreach (var signature in document.RootElement.GetProperty("Signatures").EnumerateArray())
            {
                writer.WriteStartObject();
                writer.WriteString("Id", signature.GetProperty("Id").GetString());
                writer.WriteString("OperationId", signature.GetProperty("OperationId").GetString());
                writer.WriteString("Disposition", signature.GetProperty("Disposition").GetString());
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return [.. buffer.WrittenSpan, (byte)'\n'];
    }
}
