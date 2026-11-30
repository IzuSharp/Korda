using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Execution.Metadata;
using Korda.Orm.PostgreSql;
using Korda.Orm.Schema;
using Npgsql;

internal static partial class Program
{
    private static async Task Main(string[] args)
    {
        if (args[0] == "native" && RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required");
        var settings = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(args[1])) { Pooling = false };
        var builder = new NpgsqlSlimDataSourceBuilder(settings.ConnectionString);
        builder.EnableKordaOffsetTime().EnableArrays().EnableRanges().EnableTransportSecurity();
        await using var dataSource = builder.Build();
        await using var owned = await PostgreSqlSession.OpenAsync(dataSource);
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var session = await PostgreSqlSession.BorrowAsync(connection);
        var services = new PostgreSqlServices(PostgreSqlProfile.Create(), PostgreSqlServices.DefaultCodecs);
        string schema = "korda_orm_" + Guid.NewGuid().ToString("N");
        await ExecuteSql($"CREATE SCHEMA {schema}");
        try
        {
            await ExecuteSql($"SET search_path TO {schema}");
            using var fixture = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream("Fixture.sql")!);
            await ExecuteSql(fixture.ReadToEnd());
            var query = Sql.Select(Sql.Literal(13L, SqlTypes.Int64).As("Value1"));
            await foreach (var item in query.StreamAsync(session))
            {
                Check(item == 13L);
                break;
            }
            Check(await query.SingleAsync(session) == 13L);
            await Scalar(connection, services);
            await Outputs(connection, services);
            await Advanced(connection, services);
            await Lifetime(connection);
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
            Console.WriteLine($"PostgreSQL {connection.ServerVersion} storage, catalog, cancellation and transactions passed.");
        }
        finally { await ExecuteSql($"DROP SCHEMA {schema} CASCADE"); }
        async Task ExecuteSql(string sql)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }
    }
    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? expression = null)
    {
        if (!ok) throw new Exception(expression);
    }
    private static async Task RoundTrip<T>(NpgsqlConnection conn, PostgreSqlServices services, SqlType<T> type, T value, Func<T, T, bool>? same = null)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT $1, $2";
        for (int i = 0; i < 2; i++)
            cmd.Parameters.Add(services.Parameters.Create(cmd, type, value, new(default, -1, i, "", type.Descriptor)));
        Check(cmd.Parameters[0].ParameterName == "" && cmd.Parameters[1].ParameterName == "");
        await cmd.PrepareAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        Check(await reader.ReadAsync());
        var read = services.BindReader<T>(type.Descriptor);
        same ??= EqualityComparer<T>.Default.Equals;
        Check(same(value, read(reader, 0)) && same(value, read(reader, 1)));
    }
}
