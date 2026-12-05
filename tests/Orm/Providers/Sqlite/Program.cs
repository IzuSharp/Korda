using System.Data;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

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
            await ProfileChecks(owned, connection);
            await using var session = await SqliteSession.BorrowAsync(connection);
            var query = Sql.Select(Sql.Literal(13L, SqlTypes.Int64).As("Value1"));
            await foreach (var item in query.StreamAsync(session))
            {
                Check(item == 13L);
                break;
            }
            Check(await query.SingleAsync(session) == 13L);
            var orderedInteger = Sql.Literal(23).Asc();
            Check(await Sql.Select(Sql.PercentileCont(0.5m).WithinGroupOrderBy(orderedInteger)).SingleAsync(session) == 23d);
            Check(await Sql.Select(Sql.PercentileDisc(0.5m).WithinGroupOrderBy(orderedInteger)).SingleAsync(session) == 23m);
            var services = new SqliteServices(SqliteProfile.Create(),SqliteServices.DefaultCodecs);
            Storage(connection,services);
            JsonDateMembers(session, services.Profile);
            await CurrentInstant(session, connection, services);
            await Intervals(session, connection, services);
            await IntegerValues(session, connection, services);
            foreach (var single in new[] { float.BitIncrement(1.0f), float.BitDecrement(-1.0f), 0.1f })
                Check(await Sql.Select(Sql.Literal(single)).SingleAsync(session) == single);
            DdlScannerCases();
            await Catalog(connection);
            NestedPayload(connection, services);
            await CatalogFailures(settings);
            await Lifetime(session,connection,settings,services);
            Console.WriteLine($"SQLite {connection.ServerVersion} storage, catalog and lifetime passed.");
        }
        finally { Directory.Delete(dir,true); }
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? expression = null)
    {
        if (!ok) throw new Exception(expression);
    }

}
