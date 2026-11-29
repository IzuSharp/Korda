namespace Korda.Orm;

internal sealed record DefaultNode(SqlTypeDescriptor Type) : SqlNode(NodeKind.Default);
internal sealed record TryCastNode(SqlNode Value, SqlTypeDescriptor SourceType, SqlTypeDescriptor ResultType,
    string? ConversionId) : SqlNode(NodeKind.TryCast);
