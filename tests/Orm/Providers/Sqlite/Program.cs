using System.Data;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using SQLitePCL;

internal static partial class Program
{
    private static async Task Main(string[] args)
    {
        if (args is ["engine"])
        {
            using var probe = new SqliteConnection("Data Source=:memory:");
            probe.Open();
            return;
        }
        if (args is ["native"] && RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required.");
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string settings = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dir,"test.sqlite"), Pooling = false }.ToString();
            await using var owned = await SqliteSession.OpenAsync(settings);
            await using var connection = new SqliteConnection(settings);
            await connection.OpenAsync();
            var handle = connection.Handle!;
            raw.sqlite3_db_config(handle, raw.SQLITE_DBCONFIG_DQS_DML, 1,out _);
            try { await using var invalid = await SqliteSession.BorrowAsync(connection); throw new Exception("DQS accepted"); }
            catch (KordaOrmException e) when (e.Code == "KORM-EXEC-001") { }
            Check(raw.sqlite3_db_config(handle,raw.SQLITE_DBCONFIG_DQS_DML,-1,out int current) == raw.SQLITE_OK && current == 1);
            raw.sqlite3_db_config(handle, raw.SQLITE_DBCONFIG_DQS_DML,0,out _);
            raw.sqlite3_db_config(handle, raw.SQLITE_DBCONFIG_DQS_DDL,0,out _);
            await using var session = await SqliteSession.BorrowAsync(connection);
            var query = Sql.Select(Sql.Literal(13L, SqlTypes.Int64).As("Value1"));
            await foreach (var item in query.StreamAsync(session))
            {
                Check(item == 13L);
                break;
            }
            Check(await query.SingleAsync(session) == 13L);
            var services = new SqliteServices(SqliteProfile.Create(),SqliteServices.DefaultCodecs);
            Storage(connection,services);
            DdlScannerCases();
            await Catalog(connection);
            await CatalogFailures(settings);
            await Lifetime(connection,settings,services);
            Console.WriteLine($"SQLite {connection.ServerVersion} storage, catalog and lifetime passed.");
        }
        finally { Directory.Delete(dir,true); }
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? expression = null)
    {
        if (!ok) throw new Exception(expression);
    }

}
