namespace Korda.Orm;

internal static class MariaDbCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        MariaDbProfile.ValidateSettings(profile);
        return ExpansionCatalog.Describe(profile);
    }
}
