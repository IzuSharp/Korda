namespace Korda.Orm;

internal static class MariaDbCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        MariaDbProfile.ValidateSettings(profile);
        return ExpansionCatalog.Describe(profile);
    }

    internal static bool SupportsInterval(SqlProfile profile)
    {
        if (profile.MinimumVersion is not { } start || profile.MaximumExclusive is not { } end) return false;
        // Version omits Build or Revision as -1. Database versions treat an omitted component as zero.
        var minimum = Normalize(start);
        var maximum = Normalize(end);
        return minimum >= new Version(11, 8, 0, 0) && minimum < maximum && maximum <= new Version(11, 9, 0, 0);
    }

    private static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
}
