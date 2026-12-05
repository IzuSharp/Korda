using System.Diagnostics;
using Korda.Orm;
using Korda.Orm.Execution;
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
        await using var sessionWithTimeout = await PostgreSqlSession.BorrowAsync(conn, options: new(TimeoutSeconds: 1));
        var profile = PostgreSqlProfile.Create();
        var insert = SqlTemplates.DeclareMutation("INSERT INTO users VALUES (7,'cancelled',20,1,NULL)", profile, []);
        try
        {
            await insert.Bind(ParameterValues.Empty).ExecuteAsync(sessionWithTimeout, new CancellationToken(true));
            throw new InvalidOperationException("A pre-cancelled PostgreSQL insert executed.");
        }
        catch (OperationCanceledException) { }
        var shape = ResultShape.Flat([new(0, "id", SqlTypes.Int64.Descriptor)]);
        var ids = SqlTemplates.Declare<long>("SELECT id FROM users ORDER BY id", profile, [], shape);
        var delay = SqlTemplates.Declare<long>("SELECT 1::bigint AS id FROM pg_sleep(10)", profile, [], shape);
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
        var timer = Stopwatch.StartNew();
        try
        {
            await delay.Bind(ParameterValues.Empty).SingleAsync(sessionWithTimeout, stop.Token);
            throw new InvalidOperationException("A running PostgreSQL query ignored cancellation.");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        Check(timer.Elapsed < TimeSpan.FromSeconds(5));
        Check((await ids.Bind(ParameterValues.Empty).ToListAsync(sessionWithTimeout)).SequenceEqual([1L,2L,3L,4L,5L]));
        try
        {
            await delay.Bind(ParameterValues.Empty).SingleAsync(sessionWithTimeout);
            throw new InvalidOperationException("The PostgreSQL session ignored its one-second timeout.");
        }
        catch (NpgsqlException error) when (error.InnerException is TimeoutException) { }
        Check((await ids.Bind(ParameterValues.Empty).ToListAsync(sessionWithTimeout)).SequenceEqual([1L,2L,3L,4L,5L]));
    }
}
