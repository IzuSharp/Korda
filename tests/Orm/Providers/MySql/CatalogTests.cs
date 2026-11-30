using System.Diagnostics;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.MySql;
using Korda.Orm.Schema;
using MySqlConnector;

internal static class CatalogTests
{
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
