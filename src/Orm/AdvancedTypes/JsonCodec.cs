using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Korda.Orm;

/// <summary>Owns JSON value graphs using only the explicitly supplied serializer metadata.</summary>
public sealed class JsonCodec<T>
{
    private readonly JsonTypeInfo<T> typeInfo;

    private JsonCodec(JsonTypeInfo<T> typeInfo) => this.typeInfo = typeInfo;

    /// <summary>Declares a closed serialization contract, suitable for Native AOT.</summary>
    public static JsonCodec<T> Create(JsonTypeInfo<T> typeInfo) => new(typeInfo ??
        throw new KordaOrmException("KORM-TYPE-004", "JsonCodec", "No static codec for 'json' is registered in profile 'neutral'."));

    /// <summary>Serializes immediately and reads back an independently owned value graph.</summary>
    public T Snapshot(T value) => Read(Write(value));

    /// <summary>Serializes one value and validates the UTF-8 byte and depth budgets.</summary>
    public JsonText Write(T value) => JsonText.ParseUtf8(JsonSerializer.SerializeToUtf8Bytes(value, typeInfo));

    /// <summary>Deserializes a validated JSON value using this codec's original metadata.</summary>
    public T Read(JsonText value) => JsonSerializer.Deserialize(value.Utf8.Span, typeInfo)!;
}
