namespace Korda.Orm;

// Use the one profile snapshot throughout a render, including existing expansion helpers
// that ask the active profile for a specific capability during SQL emission.
internal sealed class Capability(IDialectRules dialect, DialectCapabilitySet snapshot) : IDialectRules
{
    public DialectCapabilitySet DescribeCapabilities(SqlProfile profile) =>
        snapshot.ProfileMetadata == profile ? snapshot : throw ExpansionSelect.Unsupported(profile, "profile.capability-mismatch");

    public SqlNode Lower(SqlNode root, SqlProfile profile) => dialect.Lower(root, profile);
    public SqlNode Lower(SqlNode root, SqlProfile profile, Action<string> appliedRule) =>
        dialect.Lower(root, profile, appliedRule);
    public string FormatParameter(string placeholder, SqlTypeDescriptor type, ISqlWriter writer) =>
        dialect.FormatParameter(placeholder, type, writer);
    public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence) => dialect.Write(node, writer, parentPrecedence);
}
