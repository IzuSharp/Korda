using System.Text.Json.Serialization.Metadata;
using Korda.Orm;

internal static class Valid
{
    internal static JsonCodec<T> Codec<T>(JsonTypeInfo<T> metadata) => JsonCodec<T>.Create(metadata);
    internal static SqlRange<long> Unbounded => SqlRange<long>.Create(
        RangeBound<long>.Infinite, RangeBound<long>.Infinite, Comparer<long>.Default);
}
