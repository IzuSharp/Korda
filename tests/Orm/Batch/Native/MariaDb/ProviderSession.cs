using System.Data.Common;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class ProviderSession
{
    internal static async Task Run(Func<OrmSession, DbConnection, Func<DbTransaction, Task<OrmSession>>, Task> check)
    {
        var settings = new MySqlConnectionStringBuilder(Environment.GetEnvironmentVariable("KORDA_TEST_MARIADB")
            ?? throw new InvalidOperationException("Set KORDA_TEST_MARIADB.")) { NoBackslashEscapes = true };
        await using var connection = new MySqlConnection(settings.ConnectionString);
        await connection.OpenAsync();
        Task<OrmSession> Borrow(DbTransaction? tx) => MySqlSession.BorrowAsync(connection, Korda.Orm.DatabaseFamily.MariaDb, (MySqlTransaction?)tx);
        await using var session = await Borrow(null);
        await check(session, connection, tx => Borrow(tx));
    }
}
