using System.Text.Json.Serialization.Metadata;
using Korda.Orm;

internal static class WrongMetadata
{
    internal static JsonCodec<int> Codec(JsonTypeInfo<string> metadata) => JsonCodec<int>.Create(metadata);
}
