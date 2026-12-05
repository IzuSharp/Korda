namespace Korda.Orm;

internal sealed class MariaDbLowering(SqlProfile profile) : SqlTreeRewriter
{
    protected override SqlNode RewriteNode(SqlNode node)
    {
        if (node is ColumnNode or ParameterNode)
            MariaDbTypeNames.Validate(node, profile);
        return Children(node);
    }

    internal static string? InvalidIntervalPath(SqlProfile profile)
    {
        if (profile.MinimumVersion is not { } start) return "Profile.MinimumVersion";
        if (profile.MaximumExclusive is not { } end) return "Profile.MaximumExclusive";
        // Version omits Build or Revision as -1. Database versions treat an omitted component as zero.
        var minimum = Normalize(start);
        var maximum = Normalize(end);
        if (minimum.Major != 11 || minimum.Minor != 8) return "Profile.MinimumVersion";
        return minimum >= maximum || maximum > new Version(11, 9, 0, 0) ? "Profile.MaximumExclusive" : null;
    }

    private static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));

    internal static KordaOrmException Unsupported(SqlProfile profile, string operation, string feature, string path) =>
        new("KORM-DIALECT-001", operation, $"Feature '{feature}' is not supported by profile '{profile.Family}'.")
            { Profile = profile, ExpressionPath = path };
}
