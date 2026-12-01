using System.Buffers;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Korda.Orm.Precompile.Protocol;

internal sealed class ProtocolException(string code, string message) : Exception(message)
{
    internal string Code { get; } = code;
}

internal static class CompilerProtocol
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new ExactEnum<CompilerOutcome>(), new ExactEnum<ProtocolSeverity>(), new StringMap() }
    };

    internal static CompilerRequest ReadRequest(string path)
    {
        var request = Read<CompilerRequest>(path);
        if (request.SchemaVersion != 1 || request.ContractVersion != "0.4.0" || request.RulesVersion != "0.3.0")
            throw new ProtocolException("ORMPC001", "Unsupported compiler request contract.");
        ValidatePolicy(request.Mode, request.MaxVariants, request.MaxSqlBytes);
        if (!IsDigest(request.CatalogHash) || request.Output.InputHash != Fingerprint(request))
            throw new ProtocolException("ORMPC018", "The request content or catalogue hash is invalid.");
        return request;
    }

    internal static void ValidatePolicy(string mode, int maxVariants, int maxSqlBytes)
    {
        if (mode is not ("Auto" or "Require") || maxVariants is < 1 or > 1024 ||
            maxSqlBytes is < 1 or > 67_108_864)
            throw new ProtocolException("ORMPC006", "Invalid enabled mode or compiler budget.");
    }

    internal static CompilerResult ReadResult(string path) => Read<CompilerResult>(path);
    internal static void WriteRequest(string path, CompilerRequest value)
    {
        ProtocolPaths.Validate(value, path, value.Output.ResultManifestPath);
        Write(path, value);
    }
    internal static void WriteResult(string path, CompilerResult value) => Write(path, value);

    internal static string Fingerprint(CompilerRequest request)
    {
        var json = JsonSerializer.SerializeToElement(request, Options);
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        foreach (var property in json.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            // Coordination paths, invocation IDs and retained file inventories only describe output ownership.
            if (property.Name == "output") continue;
            writer.WritePropertyName(property.Name);
            WriteOrdered(writer, property.Value);
        }
        writer.WriteEndObject();
        writer.Flush();
        return Convert.ToHexStringLower(SHA256.HashData(buffer.WrittenSpan));
    }

    internal static void ValidateResult(CompilerRequest request, CompilerResult result, int exitCode)
    {
        if (result.SchemaVersion != request.SchemaVersion || result.ContractVersion != request.ContractVersion)
            throw new ProtocolException("ORMPC001", "The response uses a different compiler protocol.");
        if (result.InputHash != request.Output.InputHash || result.InvocationId != request.Output.InvocationId)
            throw new ProtocolException("ORMPC018", "The response belongs to a different input or invocation.");
        var diagnostics = result.Diagnostics.Concat(result.Sites.SelectMany(site => site.Diagnostics)).ToArray();
        if (diagnostics.Any(d => string.IsNullOrWhiteSpace(d.Code) || string.IsNullOrWhiteSpace(d.Message) ||
            d.Source is { } r && (r.Start < 0 || r.Length < 0 || r.StartLine < 1 || r.StartColumn < 1 ||
            r.EndLine < r.StartLine || r.EndColumn < 1 || r.EndLine == r.StartLine && r.EndColumn < r.StartColumn)))
            throw Failure("The compiler result contains an invalid diagnostic or source range.");
        var errors = diagnostics.Any(d => d.Severity == ProtocolSeverity.Error);
        var agrees = (exitCode, result.Outcome) switch
        {
            (0, CompilerOutcome.Completed) => !errors,
            (1, CompilerOutcome.Rejected) => errors,
            (2, CompilerOutcome.Failed) => true,
            (130, CompilerOutcome.Cancelled) => diagnostics.Any(d => d.Code == "ORMPC019" && d.Severity == ProtocolSeverity.Error),
            _ => false
        };
        if (!agrees) throw Failure("The compiler exit code contradicts its result or diagnostics.");
    }

    internal static ProtocolException Failure(string message) => new("ORMPC019", message);
    internal static bool IsDigest(string text) => text.Length == 64 &&
        text.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static T Read<T>(string path)
    {
        try
        {
            using var input = File.OpenRead(path);
            using var json = JsonDocument.Parse(input, new JsonDocumentOptions { AllowDuplicateProperties = false });
            RejectNullElements(json.RootElement);
            return json.RootElement.Deserialize<T>(Options) ?? throw Failure("Missing protocol root.");
        }
        catch (JsonException) { throw Failure("Malformed compiler protocol JSON."); }
    }

    private static void RejectNullElements(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Null) throw Failure("Null protocol list member.");
                    RejectNullElements(item);
                }
                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject()) RejectNullElements(property.Value);
                break;
        }
    }

    private static void Write<T>(string path, T value)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(stream, value, Options);
            File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }

    private static void WriteOrdered(Utf8JsonWriter writer, JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(property.Name);
                WriteOrdered(writer, property.Value);
            }
            writer.WriteEndObject();
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in element.EnumerateArray()) WriteOrdered(writer, item);
            writer.WriteEndArray();
        }
        else element.WriteTo(writer);
    }

    // Nullable annotations on collection elements are erased in the runtime serializer contract.
    private sealed class StringMap : JsonConverter<ImmutableDictionary<string, string>>
    {
        public override ImmutableDictionary<string, string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException();
            var values = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var name = reader.GetString()!;
                if (!reader.Read() || reader.TokenType != JsonTokenType.String ||
                    !values.TryAdd(name, reader.GetString()!)) throw new JsonException();
            }
            return reader.TokenType == JsonTokenType.EndObject ? values.ToImmutable() : throw new JsonException();
        }

        public override void Write(Utf8JsonWriter writer, ImmutableDictionary<string, string> value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var pair in value.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (pair.Value is null) throw new JsonException();
                writer.WriteString(pair.Key, pair.Value);
            }
            writer.WriteEndObject();
        }
    }

    private sealed class ExactEnum<T> : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String && reader.GetString() is { } name &&
                Enum.TryParse<T>(name, out var value) && Enum.IsDefined(value) && value.ToString() == name)
                return value;
            throw new JsonException("Unknown compiler protocol enum value.");
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        {
            if (!Enum.IsDefined(value)) throw new JsonException("Unknown compiler protocol enum value.");
            writer.WriteStringValue(value.ToString());
        }
    }
}
