namespace Korda.Orm;

internal sealed class PostgreSqlLowering(SqlProfile profile) : SqlTreeRewriter
{
    protected override SqlNode RewriteNode(SqlNode node)
    {
        ValidateStorage(node, profile);
        return Children(node);
    }

    internal static void ValidateProfile(SqlProfile profile)
    {
        if (profile.Family != DatabaseFamily.PostgreSql) throw Invalid("family", "PostgreSql", "Profile.Family");
        if (profile.Placeholders != PlaceholderStyle.Numbered) throw Invalid("placeholders", "Numbered", "Profile.Placeholders");
        var min = Normalize(profile.MinimumVersion);
        var max = Normalize(profile.MaximumExclusive);
        if (min.Major != 18) throw Invalid("version", "[18.0,19.0)", "Profile.MinimumVersion");
        if (max > new Version(19, 0, 0, 0) || min >= max)
            throw Invalid("version", "[18.0,19.0)", "Profile.MaximumExclusive");
        foreach (var (key, value) in PostgreSqlProfile.RequiredSettings)
            if (profile.Settings.GetValueOrDefault(key) != value) throw Invalid(key, value);

        if (!PostgreSqlIdentifierSettings.HasCompleteFacts(profile) || profile.Settings.Any(pair =>
            pair.Key is PostgreSqlIdentifierSettings.Length or PostgreSqlIdentifierSettings.Encoding &&
            !profile.AcceptsAdditionalSetting(pair.Key, pair.Value)))
            throw Invalid(PostgreSqlIdentifierSettings.Length, "a positive byte limit paired with the database encoding");

        KordaOrmException Invalid(string setting, string required, string? path = null) => new("KORM-DIALECT-003", setting,
            $"Profile setting '{setting}' must be '{required}'.") { Profile = profile, ExpressionPath = path ?? "Profile.Settings." + setting };

        static Version Normalize(Version version) =>
            new(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0));
    }

    internal static void ValidateStorage(SqlNode node, SqlProfile profile)
    {
        if (node is not (ParameterNode or ColumnNode) ||
            SqlSemanticBuilder.RelationalFieldType(node) is not { Id.Value: "timetz" } type) return;
        var codec = profile.Rules!.DescribeCapabilities(profile).Require("scalar.offsetTime", "scalar.offsetTime");
        if (type.Facets.Precision > 6 || codec.State != SqlCapabilityState.Native ||
            !codec.RequiredCodecIds.Contains("postgresql.timetz.exact.v1"))
            throw new KordaOrmException("KORM-DIALECT-001", "scalar.offsetTime",
                $"Feature 'scalar.offsetTime' is not supported by profile '{profile.Family}'.")
                { Profile = profile, ExpressionPath = node.Kind + ".Type" };
    }
}
