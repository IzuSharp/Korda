namespace Korda.Orm;

internal static class SqliteCapabilityTable
{
    internal static DialectCapabilitySet Resolve(SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.Sqlite)
        {
            try { return ExpansionCatalog.Describe(profile); }
            catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001")
            {
                throw new KordaOrmException("KORM-DIALECT-003", "Sqlite.Profile",
                    "SQLite's version interval, placeholder style or structural settings do not match the profile.", error)
                    { Profile = profile };
            }
        }
        throw new KordaOrmException("KORM-DIALECT-003", "Sqlite.Profile", "The rules require the SQLite database family.")
            { Profile = profile };
    }
}
