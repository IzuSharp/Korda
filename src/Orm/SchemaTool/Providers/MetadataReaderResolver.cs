using System.Data.Common;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.MySql;
using Korda.Orm.PostgreSql;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace Korda.Orm.SchemaTool;

internal static class MetadataReaderResolver
{
    internal static DbConnection Create(DatabaseFamily family, string connectionString) => family switch
    {
        DatabaseFamily.PostgreSql => new NpgsqlConnection(connectionString),
        DatabaseFamily.Sqlite => new SqliteConnection(connectionString),
        DatabaseFamily.MySql or DatabaseFamily.MariaDb => new MySqlConnection(connectionString),
        _ => throw new ArgumentException()
    };

    internal static async Task<(ISchemaCatalogReader Reader, SqlProfile Profile)> Resolve(DatabaseFamily family,
        DbConnection connection, CancellationToken token) => family switch
    {
        DatabaseFamily.PostgreSql => (new PostgreSqlCatalogReader(),
            await PostgreSql.ServerProfile.ReadAsync((NpgsqlConnection)connection, null, token)),
        DatabaseFamily.Sqlite => (new SqliteCatalogReader(),
            Sqlite.ServerProfile.Verify((SqliteConnection)connection, null, true, null, token)),
        DatabaseFamily.MySql or DatabaseFamily.MariaDb => (new MySqlCatalogReader(),
            (await MySql.ServerProfile.ReadAsync((MySqlConnection)connection, family, null, null, token)).Profile),
        _ => throw new ArgumentException()
    };
}
