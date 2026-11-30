using Korda.Orm;

// The complete generated catalogue supplies the capability side of the test contract.
// These fixtures delegate SQL writing to the production visitor.
internal static class RenderProfiles
{
    internal static SqlProfile For(DatabaseFamily family, IDialectRules? rules = null)
    {
        var profile = ExpansionFixtureProfiles.For(family);
        return profile with { Rules = rules ?? new Rules() };
    }

    internal sealed class Rules : IDialectRules
    {
        internal int Descriptions;
        internal int Lowerings;
        internal Func<SqlNode, SqlNode>? Rewrite;
        internal string[] AppliedRules = [];
        public DialectCapabilitySet DescribeCapabilities(SqlProfile profile)
        {
            Interlocked.Increment(ref Descriptions);
            return ExpansionCatalog.Describe(profile);
        }
        public SqlNode Lower(SqlNode root, SqlProfile profile)
        {
            Interlocked.Increment(ref Lowerings);
            return Rewrite is null ? root : Rewrite(root);
        }
        public SqlNode Lower(SqlNode root, SqlProfile profile, Action<string> appliedRule)
        {
            foreach (var rule in AppliedRules) appliedRule(rule);
            return Lower(root, profile);
        }
        public void Write(SqlNode node, ISqlWriter writer, int parentPrecedence) =>
            writer.VisitCore(node, parentPrecedence);
    }
}
