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
                add.CommandText = "INSERT INTO users VALUES(6,'Iris',20,1,NULL)";
                await add.ExecuteNonQueryAsync();
                await tx.SaveAsync("nested");
                add.CommandText = "DELETE FROM users WHERE id=6";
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
        cmd.CommandTimeout = 1;
        try { await cmd.ExecuteNonQueryAsync(); throw new Exception("A one-second timeout did not expire"); }
        catch (NpgsqlException e) when (e.InnerException is TimeoutException) { }
        cmd.CommandText = "SELECT array_agg(id ORDER BY id)::text FROM users";
        Check((string)(await cmd.ExecuteScalarAsync())! == "{1,2,3,4,5}");
    }
}
