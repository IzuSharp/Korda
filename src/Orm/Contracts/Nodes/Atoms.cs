namespace Korda.Orm;

internal sealed record QualifiedAsteriskNode(RelationId Relation, SqlName Name) : SqlNode(NodeKind.QualifiedAsterisk);
internal sealed record NoConditionNode() : SqlNode(NodeKind.NoCondition);
internal sealed record CollatedNode(SqlNode Value, SqlName Collation, SqlTypeDescriptor Type) : SqlNode(NodeKind.Collated);
internal sealed record DefaultNode(SqlTypeDescriptor Type) : SqlNode(NodeKind.Default);
internal sealed record TryCastNode(SqlNode Value, SqlTypeDescriptor SourceType, SqlTypeDescriptor ResultType,
    string? ConversionId) : SqlNode(NodeKind.TryCast);
