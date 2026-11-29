using System.Text.Json;
using System.Text.Json.Serialization;

namespace Korda.Orm.Conformance;

internal sealed record Upstream(string Commit, string Symbol, string Path);
internal sealed record ParameterSpec(string LogicalId, int Ordinal, int ElementIndex, string SqlType, bool Nullable);
internal sealed record ColumnSpec(int Ordinal, string Alias, string SqlType, bool Nullable, ColumnSpec[]? Nested)
{
    public string? CollectionOrder { get; init; }
}
internal sealed record Difference(string Reason, string RuleId, string ExpectedKorda, string UpstreamBehavior);
internal sealed record RowComparison(string Mode, int[] KeyOrdinals);
internal sealed record DatabaseError(string Category, string[] DriverCodes);

internal sealed record OracleCase(
    int SchemaVersion, string Id, string Family, string[] Profiles, Upstream Upstream, string Construction,
    ParameterSpec[] Parameters, ColumnSpec[] Result, Dictionary<string, string?> ExpectedSql,
    OracleValue[][] ExpectedRows, JsonElement ExpectedDiagnostic, Difference? Difference)
{
    public RowComparison? RowComparison { get; init; }
    public double? FloatTolerance { get; init; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NullValue), "null")]
[JsonDerivedType(typeof(BooleanValue), "boolean")]
[JsonDerivedType(typeof(IntegerValue), "int64")]
[JsonDerivedType(typeof(DecimalValue), "decimal")]
[JsonDerivedType(typeof(DoubleValue), "double")]
[JsonDerivedType(typeof(TextValue), "text")]
[JsonDerivedType(typeof(BytesValue), "bytes")]
[JsonDerivedType(typeof(ArrayValue), "array")]
[JsonDerivedType(typeof(RowValue), "row")]
internal abstract record OracleValue;
internal sealed record NullValue : OracleValue;
internal sealed record BooleanValue(bool Value) : OracleValue;
internal sealed record IntegerValue(string Value) : OracleValue;
internal sealed record DecimalValue(string Value) : OracleValue;
internal sealed record DoubleValue(string Value) : OracleValue;
internal sealed record TextValue(string Value) : OracleValue;
internal sealed record BytesValue(string Value) : OracleValue;
internal sealed record ArrayValue(OracleValue[] Value) : OracleValue;
internal sealed record RowValue(OracleValue[] Value) : OracleValue;

internal sealed record SourceFile(string Path, string Blob, string[] Symbols);
internal sealed record SourceIndex(string Repository, string Release, string Commit, SourceFile[] Files);
