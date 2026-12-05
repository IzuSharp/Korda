namespace Korda.Orm;

// Core writing and the generated capability catalogue own the jOOQ 3.21.10
// SelectQueryImpl, InsertQueryImpl, AbstractDMLQuery and SortFieldImpl adaptations.
// Keep dialect callbacks on the same path for compile-time and runtime models.
internal sealed class PostgreSqlWriter : IDialectRules
{
    internal static PostgreSqlWriter Instance { get; } = new();

    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) => PostgreSqlCapabilityTable.Resolve(profile);

    public SqlNode Lower(SqlNode root, SqlProfile profile) => NestedLowering.Lower(root, profile);

    // PostgreSQL transmits a domain using its base representation. Restore its SQL identity at every occurrence.
    public string FormatParameter(string placeholder, SqlTypeDescriptor type, ISqlWriter writer) =>
        type.Id.Value.StartsWith("pg.domain|", StringComparison.Ordinal)
            ? "CAST(" + placeholder + " AS " + PostgreSqlTypeNames.ForCast(type, writer) + ")" : placeholder;

    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence)
    {
        if (node is ParameterNode or ColumnNode &&
            SqlSemanticBuilder.RelationalFieldType(node) is { Id.Value: "timetz" } offsetTime)
            PostgreSqlLowering.ValidateOffsetTime(offsetTime, writer.Profile);

        switch (node)
        {
            case CastNode { ValuesParameterType: false } cast:
                string target = PostgreSqlTypeNames.ForCast(cast.ResultType, writer);
                writer.Write("CAST(");
                writer.Visit(cast.Value, 0);
                writer.Write(" AS " + target + ")");
                break;
            case TruthNode { Value: null }:
                writer.Write("CAST(NULL AS boolean)");
                break;
            case LiteralNode literal when PostgreSqlLiteralWriter.TryWrite(literal, writer):
                break;
            default:
                writer.VisitCore(node, parentPrecedence);
                break;
        }
    }
}
