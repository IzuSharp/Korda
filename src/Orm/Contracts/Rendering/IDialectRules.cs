namespace Korda.Orm;

internal interface IDialectRules
{
    DialectCapabilitySet DescribeCapabilities(SqlProfile profile);
    SqlNode Lower(SqlNode root, SqlProfile profile);
    // Existing dialects retain their pure lowering entry. Traced implementations report a rule
    // only when its checked transform actually applies to this invocation.
    SqlNode Lower(SqlNode root, SqlProfile profile, Action<string> appliedRule) => Lower(root, profile);
    string FormatParameter(string placeholder, SqlTypeDescriptor type, ISqlWriter writer) => placeholder;
    void Write(SqlNode node, ISqlWriter writer, int parentPrecedence);
}

internal interface ISqlWriter
{
    SqlProfile Profile { get; }
    void Write(string sql);
    void Visit(SqlNode node, int parentPrecedence);
    void VisitCore(SqlNode node, int parentPrecedence);
    // The dialect supplies escaping for quoted identifiers. Identifier composes explicit
    // segment modes before delegating default and quoted names to the dialect.
    string Quote(SqlName name);
    string Identifier(SqlName name)
    {
        if (!Enumerable.Range(0, name.Segments.Length).Any(name.IsBare)) return Quote(name);
        return string.Join(".", Enumerable.Range(0, name.Segments.Length).Select(i =>
            name.IsBare(i) ? name.Segments[i] : Quote(name.Slice(i, 1))));
    }

    string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type)
        => NextParameter(slot, elementIndex, type, ParameterValueConstraint.None);
    string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint);
}
