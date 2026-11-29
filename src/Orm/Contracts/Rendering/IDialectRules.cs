namespace Korda.Orm;

internal interface IDialectRules
{
    DialectCapabilitySet DescribeCapabilities(SqlProfile profile);
    SqlNode Lower(SqlNode root, SqlProfile profile);
    void Write(SqlNode node, ISqlWriter writer, int parentPrecedence);
}

internal interface ISqlWriter
{
    SqlProfile Profile { get; }
    void Write(string sql);
    void Visit(SqlNode node, int parentPrecedence);
    void VisitCore(SqlNode node, int parentPrecedence);
    string Quote(SqlName name);

    string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type)
        => NextParameter(slot, elementIndex, type, ParameterValueConstraint.None);
    string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint);
}
