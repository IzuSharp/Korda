using System.Data.Common;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using SQLitePCL;

internal static class ProviderSession
{
    internal static async Task Run(Func<OrmSession, DbConnection, Func<DbTransaction, Task<OrmSession>>, Task> check)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:;Pooling=false");
        await connection.OpenAsync();
        foreach (var flag in new[] { raw.SQLITE_DBCONFIG_DQS_DML, raw.SQLITE_DBCONFIG_DQS_DDL })
            if (raw.sqlite3_db_config(connection.Handle, flag, 0, out _) != raw.SQLITE_OK)
                throw new InvalidOperationException("Could not disable SQLite DQS.");
        Task<OrmSession> Borrow(DbTransaction? tx) => SqliteSession.BorrowAsync(connection, (SqliteTransaction?)tx);
        await using var session = await Borrow(null);
        await check(session, connection, tx => Borrow(tx));
    }
}
