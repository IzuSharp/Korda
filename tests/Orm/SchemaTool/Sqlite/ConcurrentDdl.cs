using System.Data.Common;
using Korda.Orm;
using Korda.Orm.SchemaTool;
using Microsoft.Data.Sqlite;

internal static class ConcurrentDdl
{
    internal static async Task<int> Run(string endpointVariable, string output)
    {
        string settings = Environment.GetEnvironmentVariable(endpointVariable) ?? throw new ArgumentException();
        using var writer = new SqliteConnection(settings);
        writer.Open();
        int sweeps = 0;
        bool disposed = false;
        string[] args = ["acquire", "--provider", "sqlite", "--profile", "sqlite-3.45",
            "--connection-env", endpointVariable, "--output", output];
        int exit = await SchemaCli.Run(args, default, (options, token) =>
            AcquireCommand.Run(options, token, Create, MetadataReaderResolver.Resolve));
        if (sweeps != 2 || !disposed)
            throw new InvalidOperationException("The CLI must compare both catalog scans and dispose its connection.");
        return exit;

        DbConnection Create(DatabaseFamily family, string endpoint)
        {
            if (family != DatabaseFamily.Sqlite) throw new InvalidOperationException("Expected a SQLite connection.");
            var connection = new CatalogConnection(endpoint, command =>
            {
                if (!command.Contains("FROM pragma_table_list", StringComparison.Ordinal) || ++sweeps != 2) return;
                using var ddl = writer.CreateCommand();
                ddl.CommandText = "CREATE TABLE late_schema_change (id INTEGER PRIMARY KEY)";
                ddl.ExecuteNonQuery();
            });
            connection.Disposed += (_, _) => disposed = true;
            return connection;
        }
    }

    // The reader and both connections use SQLite. Only the instant of the independent DDL is controlled.
    private sealed class CatalogConnection(string settings, Action<string> beforeRead) : SqliteConnection(settings)
    {
        public override SqliteCommand CreateCommand() => new CatalogCommand(beforeRead) { Connection = this };
    }

    private sealed class CatalogCommand(Action<string> beforeRead) : SqliteCommand
    {
        public override SqliteDataReader ExecuteReader()
        {
            beforeRead(CommandText);
            return base.ExecuteReader();
        }
    }
}
