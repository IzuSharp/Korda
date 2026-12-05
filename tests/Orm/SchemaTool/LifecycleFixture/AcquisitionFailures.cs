using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.SchemaTool;
using Microsoft.Data.Sqlite;
using SQLitePCL;

internal static class AcquisitionFailures
{
    internal static async Task<int> Run(string failure, string output)
    {
        const string variable = "KORDA_SCHEMA_ACCESS_FIXTURE";
        int created = 0, disposed = 0, resolved = 0, denied = 0;
        string[] args = ["acquire", "--provider", "sqlite", "--profile", "sqlite-3.45",
            "--connection-env", variable, "--output", output];
        int exit = await SchemaCli.Run(args, default, (options, token) =>
            AcquireCommand.Run(options, token, Create, Resolve));
        if (created != 1 || disposed != 1 || (failure == "unreachable" ? resolved != 0 :
            failure != "denied" || resolved != 1 || denied == 0))
            throw new InvalidOperationException("Unexpected connection ownership or catalogue access.");
        return exit;

        DbConnection Create(DatabaseFamily family, string settings)
        {
            created++;
            var connection = MetadataReaderResolver.Create(family, settings);
            connection.Disposed += (_, _) => disposed++;
            return connection;
        }

        async Task<(ISchemaCatalogReader, SqlProfile)> Resolve(DatabaseFamily family, DbConnection db, CancellationToken token)
        {
            resolved++;
            var result = await MetadataReaderResolver.Resolve(family, db, token);
            var sqlite = (SqliteConnection)db;
            delegate_authorizer guard = (_, action, _, _, _, _) =>
            {
                if (action != raw.SQLITE_READ) return raw.SQLITE_OK;
                denied++;
                return raw.SQLITE_DENY;
            };
            if (raw.sqlite3_set_authorizer(sqlite.Handle!, guard, null) != raw.SQLITE_OK)
                throw new InvalidOperationException("SQLite could not install the catalogue read restriction.");
            return result;
        }
    }
}
