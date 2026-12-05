using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Korda.Orm;

internal static class SqliteJsonOffsetTimestamp
{
    // The selected literal instant already determines UTC. No database or host
    // timezone is needed. Keep the JSON shape and the SQL path evaluation intact.
    internal static LiteralNode? Normalize(SqlNode source, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps,
        bool dynamicPath, bool query)
    {
        if (source is not LiteralNode { Value: TypedLiteral.TextValue original } literal ||
            !SqliteJsonLiteralInput.Proves(source, steps, dynamicPath, value => TryInstant(value, out _), singletonArraysOnly: query))
            return null;
        using var document = JsonDocument.Parse(original.Value);
        var output = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(output)) Write(document.RootElement, writer);
        return literal with { Value = new TypedLiteral.TextValue(Encoding.UTF8.GetString(output.WrittenSpan)) };
    }

    private static bool TryInstant(JsonElement item, out DateTimeOffset value)
    {
        value = default;
        if (item.ValueKind != JsonValueKind.String) return false;
        var text = item.GetString()!;
        bool zulu = text.EndsWith('Z');
        int end = text.Length - (zulu ? 1 : 6);
        if (end < 19 || !zulu && text[end] is not ('-' or '+')) return false;
        if (end > 19 && (end is < 21 or > 26 || text[19] != '.' || text.AsSpan(20, end - 20).ContainsAnyExceptInRange('0', '9')))
            return false;
        string format = end == 19 ? "yyyy-MM-dd'T'HH:mm:ss" : "yyyy-MM-dd'T'HH:mm:ss.FFFFFF";
        return DateTimeOffset.TryParseExact(text, format + (zulu ? "'Z'" : "zzz"), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value);
    }

    private static void Write(JsonElement item, Utf8JsonWriter writer)
    {
        switch (item.ValueKind)
        {
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var element in item.EnumerateArray()) Write(element, writer);
                writer.WriteEndArray();
                break;
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in item.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    Write(property.Value, writer);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.String when TryInstant(item, out var instant):
                writer.WriteStringValue(instant.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture));
                break;
            default:
                item.WriteTo(writer);
                break;
        }
    }
}
