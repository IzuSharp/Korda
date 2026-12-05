using System.Diagnostics;
using Korda.Orm;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.MySql;
using Korda.Orm.Schema;
using MySqlConnector;

internal static class CatalogTests
{
    internal static async Task CheckTransactionAdmission(MySqlConnection connection, SchemaReadOptions options)
    {
        var catalog = new MySqlCatalogReader();
        await using var command = connection.CreateCommand();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            try
            {
                await catalog.ReadAsync(connection, options);
                throw new InvalidDataException("Catalog acquisition accepted a caller-owned ADO.NET transaction.");
            }
            catch (InvalidOperationException) { }
            command.Transaction = transaction;
            command.CommandText = "SELECT 1";
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
                throw new InvalidDataException("The caller's transaction was unusable after catalog rejection.");
            await transaction.RollbackAsync();
        }

        if (options.Profile.Family != DatabaseFamily.MariaDb) return;
        command.Transaction = null;
        foreach (string mode in new[] { "READ ONLY", "READ WRITE" })
        {
            command.CommandText = "START TRANSACTION " + mode;
            await command.ExecuteNonQueryAsync();
            try
            {
                try
                {
                    await catalog.ReadAsync(connection, options);
                    throw new InvalidDataException("Catalog acquisition accepted a SQL-opened MariaDB transaction.");
                }
                catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { }
                command.CommandText = "SELECT @@session.in_transaction";
                if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1)
                    throw new InvalidDataException("Catalog acquisition changed the caller's MariaDB transaction.");
            }
            finally
            {
                command.CommandText = "ROLLBACK";
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    internal static async Task CheckTemporaryTables(MySqlConnection connection, SchemaReadOptions options)
    {
        await using var command = connection.CreateCommand();
        var catalog = new MySqlCatalogReader();
        command.CommandText = "CREATE TEMPORARY TABLE korda_driver_temporary_only(t INT PRIMARY KEY)";
        await command.ExecuteNonQueryAsync();
        try
        {
            var snapshot = await catalog.ReadAsync(connection, options);
            if (snapshot.Relations.Any(r => r.Name.Name == "korda_driver_temporary_only"))
                throw new InvalidDataException("The persistent snapshot included a session temporary table.");
            command.CommandText = "CREATE TEMPORARY TABLE korda_driver_parent(a INT NOT NULL, b SMALLINT NOT NULL, PRIMARY KEY (a,b))";
            await command.ExecuteNonQueryAsync();
            try
            {
                await catalog.ReadAsync(connection, options);
                throw new InvalidDataException("Catalog acquisition combined a persistent relation with temporary SHOW CREATE metadata.");
            }
            catch (SchemaValidationException error) when (error.Diagnostics.Any(d => d.Code == "ORMSCHEMA007" && d.Message.Contains("shadows", StringComparison.Ordinal))) { }
            finally
            {
                command.CommandText = "DROP TEMPORARY TABLE korda_driver_parent";
                await command.ExecuteNonQueryAsync();
            }
        }
        finally
        {
            command.CommandText = "DROP TEMPORARY TABLE korda_driver_temporary_only";
            await command.ExecuteNonQueryAsync();
        }
    }

    internal static async Task CheckCoherence(MySqlConnection connection, string endpoint, SchemaReadOptions options)
    {
        // Use the pinned driver's command-completion event to place a real write
        // exactly after the final query of pass one without timing sleeps.
        await using var writer = new MySqlConnection(endpoint);
        await writer.OpenAsync();
        await Observe("INSERT INTO korda_driver_values(a,b,unsigned_value,text_value) VALUES (1,1,7,'counter')", false);
        await Observe("ALTER TABLE korda_driver_values COMMENT='changed between metadata passes'", true);

        async Task Observe(string change, bool expectDrift)
        {
            int writes = 0;
            using var listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "MySqlConnector",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = activity =>
                {
                    if (activity.GetTagItem("db.query.text") is not string sql ||
                        !sql.Contains("FROM information_schema.REFERENTIAL_CONSTRAINTS",StringComparison.Ordinal) ||
                        Interlocked.CompareExchange(ref writes,1,0) != 0) return;
                    using var command = writer.CreateCommand();
                    command.CommandText = change;
                    command.ExecuteNonQuery();
                }
            };
            ActivitySource.AddActivityListener(listener);
            try
            {
                await new MySqlCatalogReader().ReadAsync(connection,options);
                if (expectDrift) throw new InvalidOperationException("Catalog comparison missed a structural DDL change.");
            }
            catch (SchemaValidationException error) when (expectDrift && error.Diagnostics.Any(d => d.Code == "ORMSCHEMA008")) { }
            if (writes != 1) throw new InvalidOperationException("The metadata mutation did not run between passes.");
        }
    }
}
