using Korda.Orm;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.PostgreSql;
using Korda.Orm.Schema;
using Npgsql;

internal static partial class Program
{
    private static async Task Catalog(NpgsqlConnection connection, string schema)
    {
        var options = new SchemaReadOptions(PostgreSqlProfile.Create(), [new(connection.Database, schema, "child_key")], [],
            new("Example.Generated", true, false), [], UnresolvedTypePolicy.Record);
        await CheckTransactionAdmission(connection, options);
        var snapshot = await new PostgreSqlCatalogReader().ReadAsync(connection, options);
        var relation = snapshot.Relations.Single();
        Check(relation.Name.Name == "child_key" && relation.Columns[0].Generation.Kind == SchemaColumnGenerationKind.IdentityAlways);
        Check(relation.Columns[3].Facets.Length == 12 && relation.Columns[4].Generation.Kind == SchemaColumnGenerationKind.ComputedStored);
        var foreign = relation.ForeignKeys.Single();
        Check(foreign.ExternalTarget && foreign.TargetColumns.Select(c => c.Name).SequenceEqual(["tenant_id", "id"]));
        Check(snapshot.Types.Single(t => t.Kind == SchemaTypeKind.Enum).EnumLabels.SequenceEqual(["sad", "ok", "happy"]));
        Check(snapshot.Types.Single(t => t.Kind == SchemaTypeKind.Domain).BaseTypeId != null);
        Check(relation.Columns[3].Nullable && relation.Columns[3].Generation.Expression == "NULL::character varying");
        Check(relation.Columns[0].Generation.Identity?.Increment == "1");
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "CREATE MATERIALIZED VIEW unsupported AS SELECT 1 AS id";
        await cmd.ExecuteNonQueryAsync();
        try
        {
            await new PostgreSqlCatalogReader().ReadAsync(connection, options with { Includes = [new(connection.Database, schema, "unsupported")] });
            throw new Exception("Unsupported PostgreSQL relation was accepted");
        }
        catch (SchemaValidationException e) when (e.Diagnostics.Any(d => d.Code == "ORMSCHEMA007")) { }
        cmd.CommandText = "SET standard_conforming_strings TO off";
        await cmd.ExecuteNonQueryAsync();
        try { await using var invalid = await PostgreSqlSession.BorrowAsync(connection); throw new Exception("Invalid setting was accepted"); }
        catch (KordaOrmException e) when (e.Code == "KORM-EXEC-001") { }
        finally { cmd.CommandText = "SET standard_conforming_strings TO on"; await cmd.ExecuteNonQueryAsync(); }
    }

    private static async Task CheckTransactionAdmission(NpgsqlConnection connection, SchemaReadOptions options)
    {
        var catalog = new PostgreSqlCatalogReader();
        await using var command = connection.CreateCommand();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            command.Transaction = transaction;
            command.CommandText = "CREATE TABLE uncommitted_catalog_marker(id integer)";
            await command.ExecuteNonQueryAsync();
            await ExpectRejected();
            command.CommandText = "SELECT count(*) FROM uncommitted_catalog_marker";
            Check((long)(await command.ExecuteScalarAsync())! == 0);
            await transaction.RollbackAsync();
        }
        command.Transaction = null;
        command.CommandText = "SELECT to_regclass('uncommitted_catalog_marker') IS NULL";
        Check((bool)(await command.ExecuteScalarAsync())!);

        // SQL-opened read-only transactions have no ADO.NET transaction object or permanent XID.
        command.CommandText = "BEGIN READ ONLY";
        await command.ExecuteNonQueryAsync();
        try
        {
            await ExpectRejected();
            command.CommandText = "SELECT current_setting('transaction_read_only') = 'on' AND pg_current_xact_id_if_assigned() IS NULL";
            Check((bool)(await command.ExecuteScalarAsync())!);
        }
        finally
        {
            command.CommandText = "ROLLBACK";
            await command.ExecuteNonQueryAsync();
        }

        command.CommandText = "SELECT value FROM generate_series(1, 2) AS value";
        await using var reader = await command.ExecuteReaderAsync();
        Check(await reader.ReadAsync() && reader.GetInt32(0) == 1);
        await ExpectRejected();
        Check(await reader.ReadAsync() && reader.GetInt32(0) == 2);

        async Task ExpectRejected()
        {
            try { await catalog.ReadAsync(connection, options); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { return; }
            throw new Exception("Catalog acquisition accepted an active caller transaction or reader.");
        }
    }
}
