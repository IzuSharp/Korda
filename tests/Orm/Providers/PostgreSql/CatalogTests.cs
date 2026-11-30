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
}
