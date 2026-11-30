using System.Data.Common;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static class ProviderSession
{
    internal static async Task Run(Func<OrmSession, DbConnection, Func<DbTransaction, Task<OrmSession>>, Task> check)
    {
        await using var source = new NpgsqlSlimDataSourceBuilder(Environment.GetEnvironmentVariable("KORDA_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Set KORDA_TEST_POSTGRES.")).Build();
        await using var connection = await source.OpenConnectionAsync();
        Task<OrmSession> Borrow(DbTransaction? tx) => PostgreSqlSession.BorrowAsync(connection, (NpgsqlTransaction?)tx);
        await using var session = await Borrow(null);
        await check(session, connection, tx => Borrow(tx));
    }
}
