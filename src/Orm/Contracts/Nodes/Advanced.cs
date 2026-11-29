using System.Collections.Immutable;

namespace Korda.Orm;

internal abstract record JsonPathSegment
{
    private JsonPathSegment() { }
    internal sealed record Property(string Name) : JsonPathSegment;
    internal sealed record Index(int Value) : JsonPathSegment;
}

internal sealed record JsonPathNode(ImmutableArray<JsonPathSegment> Segments) : SqlNode(NodeKind.JsonPath)
{
    /// <summary>Ordered, unquoted SQL identifier segments.</summary>
    public ImmutableArray<JsonPathSegment> Segments { get; init => field = Frozen.Copy(value); } = Frozen.Copy(Segments);
}
internal sealed record JsonValueNode(SqlNode Document, JsonPathNode Path,
    SqlTypeDescriptor ResultType, string? ConversionId) : SqlNode(NodeKind.JsonValue);
internal sealed record JsonTextNode(SqlNode Document, JsonPathNode Path,
    SqlTypeDescriptor ResultType, string? ConversionId) : SqlNode(NodeKind.JsonText);
internal sealed record JsonExistsNode(SqlNode Document, JsonPathNode Path) : SqlNode(NodeKind.JsonExists);
internal sealed record ArrayElementNode(SqlNode Array, SqlNode Index, SqlTypeDescriptor ResultType,
    string? ConversionId) : SqlNode(NodeKind.ArrayElement);
internal sealed record ArrayContainsNode(SqlNode Array, SqlNode Value) : SqlNode(NodeKind.ArrayContains);
internal sealed record RangeContainsNode(SqlNode Range, SqlNode Value) : SqlNode(NodeKind.RangeContains);
