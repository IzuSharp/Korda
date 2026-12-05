namespace Korda.Orm;

internal static class PostgreSqlCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        PostgreSqlLowering.ValidateProfile(profile);
        return ExpansionCatalog.Describe(profile);
    }
}
