namespace Korda.Orm;

internal static class MySqlCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        MySqlLowering.ValidateSettings(profile);
        return ExpansionCatalog.Describe(profile);
    }
}
