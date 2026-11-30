using System.Diagnostics;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task Lifetime(NpgsqlConnection conn)
    {
        await using (var tx = await conn.BeginTransactionAsync())
        {
            await using (var session = await PostgreSqlSession.BorrowAsync(conn, tx))
            {
                await using var add = conn.CreateCommand();
                add.Transaction = tx;
                add.CommandText = "INSERT INTO parent_key VALUES(1,6)";
                await add.ExecuteNonQueryAsync();
                await tx.SaveAsync("nested");
                add.CommandText = "DELETE FROM parent_key";
                await add.ExecuteNonQueryAsync();
                await tx.RollbackAsync("nested");
                await tx.ReleaseAsync("nested");
            }
            await tx.RollbackAsync();
        }
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT pg_sleep(10)";
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
        var timer = Stopwatch.StartNew();
        try { await cmd.ExecuteNonQueryAsync(timeout.Token); throw new Exception("Expected cancellation"); }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested) { }
        Check(timer.Elapsed < TimeSpan.FromSeconds(5));
        cmd.CommandText = "SELECT count(*) FROM parent_key";
        Check((long)(await cmd.ExecuteScalarAsync())! == 0);
    }
}
