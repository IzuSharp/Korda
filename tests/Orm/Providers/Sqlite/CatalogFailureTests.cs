using Korda.Orm;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.Schema;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
using SQLitePCL;

internal static partial class Program
{
    private static async Task CatalogFailures(string settings)
    {
        using var connection = new CatalogConnection(settings);
        using var external = new SqliteConnection(settings);
        connection.Open();
        external.Open();
        foreach (int flag in new[] { raw.SQLITE_DBCONFIG_DQS_DDL, raw.SQLITE_DBCONFIG_DQS_DML })
            raw.sqlite3_db_config(connection.Handle!, flag, 0, out _);
        var reader = new SqliteCatalogReader();
        var options = new SchemaReadOptions(SqliteProfile.Create(), [], [], new("Fixture.Data", true, false), [],
            UnresolvedTypePolicy.Record);
        using var version = external.CreateCommand();
        version.CommandText = "PRAGMA main.schema_version";
        object? before = version.ExecuteScalar();
        await reader.ReadAsync(connection, options);
        Check(Equals(before, version.ExecuteScalar()));

        foreach (string pragma in new[] { "database_list", "schema_version", "table_list", "table_xinfo", "index_list", "index_xinfo", "foreign_key_list" })
        {
            int ignored = 0;
            delegate_authorizer restriction = (_, action, name, _, _, _) =>
            {
                if (action != raw.SQLITE_PRAGMA || name.utf8_to_string() != pragma) return raw.SQLITE_OK;
                ignored++;
                return raw.SQLITE_IGNORE;
            };
            Check(raw.sqlite3_set_authorizer(connection.Handle!, restriction, null) == raw.SQLITE_OK);
            try
            {
                await reader.ReadAsync(connection, options);
                throw new InvalidOperationException($"The catalog accepted missing {pragma} information.");
            }
            catch (SchemaValidationException error) when (error.Diagnostics.Any(d => d.Code == "ORMSCHEMA008")) { }
            finally { Check(raw.sqlite3_set_authorizer(connection.Handle!, (delegate_authorizer)null!, null) == raw.SQLITE_OK); }
            Check(ignored > 0);
        }
        Check((await reader.ReadAsync(connection, options)).Relations.Any(r => r.Name.Name == "row_alias"));

        int sweeps = 0;
        connection.BeforeRead = sql =>
        {
            if (!sql.Contains("FROM pragma_table_list", StringComparison.Ordinal) || ++sweeps != 2) return;
            using var alter = external.CreateCommand();
            alter.CommandText = "ALTER TABLE row_alias ADD COLUMN late_change INTEGER";
            alter.ExecuteNonQuery();
        };
        try { await reader.ReadAsync(connection, options); throw new Exception("Catalog drift accepted"); }
        catch (SchemaValidationException e) when (e.Diagnostics.Any(d => d.Code == "ORMSCHEMA008")) { }
        Check(sweeps == 2 && !Equals(before, version.ExecuteScalar()));
        connection.BeforeRead = null;
        var fresh = await reader.ReadAsync(connection, options);
        Check(fresh.Relations.Single(r => r.Name.Name == "row_alias").Columns.Any(c => c.Name == "late_change"));

        using var ddl = connection.CreateCommand();
        ddl.CommandText = """
            CREATE TABLE parent_pair(a INTEGER, b INTEGER, PRIMARY KEY(a,b), UNIQUE(a));
            CREATE TABLE named_child(a INTEGER REFERENCES parent_pair(a));
            """;
        ddl.ExecuteNonQuery();
        var explicitKey = await reader.ReadAsync(connection, options);
        var parent = explicitKey.Relations.Single(r => r.Name.Name == "parent_pair");
        var child = explicitKey.Relations.Single(r => r.Name.Name == "named_child");
        Check(child.ForeignKeys.Single().TargetKeyId == parent.Keys.Single(k => k.Kind == SchemaKeyKind.Unique).Id);
        ddl.CommandText = "CREATE TABLE implicit_child(a INTEGER REFERENCES parent_pair)";
        ddl.ExecuteNonQuery();
        try { await reader.ReadAsync(connection, options); throw new Exception("Short foreign key accepted for a composite primary key."); }
        catch (SchemaValidationException e) when (e.Diagnostics.Any(d => d.Code == "ORMSCHEMA004")) { }
    }

    // Both passes execute against the real catalog. Only the instant of the independent DDL write is controlled.
    private sealed class CatalogConnection(string settings) : SqliteConnection(settings)
    {
        internal Action<string>? BeforeRead { get; set; }
        public override SqliteCommand CreateCommand() => new CatalogCommand(this) { Connection = this };
    }

    private sealed class CatalogCommand(CatalogConnection connection) : SqliteCommand
    {
        public override SqliteDataReader ExecuteReader()
        {
            connection.BeforeRead?.Invoke(CommandText);
            return base.ExecuteReader();
        }
    }
}
