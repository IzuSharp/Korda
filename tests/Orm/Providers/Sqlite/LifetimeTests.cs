using System.Data;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static async Task Lifetime(SqliteConnection connection, string settings, SqliteServices services)
    {
        var caps=services.GetExecutionCapabilities(connection);
        Check(!caps.NativeBatch && caps.MultipleResults && !services.Capabilities.InFlightCancellation);
        await using var tx = connection.BeginTransaction();
        await using(var borrowed = await SqliteSession.BorrowAsync(connection,tx))
        {
            using var cmd=connection.CreateCommand();
            cmd.Transaction=tx;
            cmd.CommandText="INSERT INTO row_alias(value) VALUES ('borrowed')";
            cmd.ExecuteNonQuery();
            tx.Save("nested");
            cmd.ExecuteNonQuery();
            tx.Rollback("nested");
            tx.Release("nested");
        }
        using var other = new SqliteConnection(settings);
        other.Open();
        using var conflict = other.CreateCommand();
        conflict.CommandTimeout=1;
        conflict.CommandText="INSERT INTO row_alias(value) VALUES ('fresh')";
        try { conflict.ExecuteNonQuery(); throw new Exception("Lock missing"); }
        catch(SqliteException e) when(e.SqliteErrorCode is 5 or 6) { }
        tx.Rollback();
        Check(connection.State==ConnectionState.Open && conflict.ExecuteNonQuery()==1);
        try { await SqliteSession.BorrowAsync(connection, cancellationToken: new CancellationToken(true)); throw new Exception("Cancellation missing"); }
        catch(OperationCanceledException) { }
    }
}
