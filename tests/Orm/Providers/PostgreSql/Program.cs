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
        builder.EnableKordaOffsetTime().EnableExtraConversions().EnableArrays().EnableRanges().EnableNetworkTypes().EnableTransportSecurity();
        await using var dataSource = builder.Build();
        await using var owned = await PostgreSqlSession.OpenAsync(dataSource);
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var session = await PostgreSqlSession.BorrowAsync(connection);
        if (args.Length == 3 && args[2] == "identifiers")
        {
            await IdentifierProfiles(connection, settings.ConnectionString);
            Console.WriteLine("Physical PostgreSQL identifier profiles matched the database encoding and byte limit.");
            return;
        }
        if (args.Length == 3 && args[2] == "extensions")
        {
            await ExtensionDatabase(connection, settings.ConnectionString);
            await IdentifierProfiles(connection, settings.ConnectionString);
        }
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
            Check(await Sql.Select(Sql.CurrentCatalog()).SingleAsync(session) == connection.Database);
            Check(await Sql.Select(Sql.CurrentSchema()).SingleAsync(session) == schema);
            Check(await Sql.Select(Sql.CurrentUser()).SingleAsync(session) == settings.Username);
            await Scalar(connection, services);
            var orderedInteger = Sql.Literal(23).Asc();
            Check(await Sql.Select(Sql.PercentileDisc(0.5m).WithinGroupOrderBy(orderedInteger)).SingleAsync(session) == 23m);
            foreach (float? number in new float?[] { -1.25f, null })
            {
                Check(await Sql.Select(Sql.Sum(Sql.Value(number))).SingleAsync(session) == number);
                Check(await Sql.Select(Sql.Avg(Sql.Value(number))).SingleAsync(session) == number);
                Check(await Sql.Select(Sql.SumDistinct(Sql.Value((double?)number))).SingleAsync(session) == number);
            }
            await IntegerValues(session, connection, services);
            JsonOutcomeDefaults(session);
            JsonNullRows(connection, session);
            await Outputs(connection, services);
            await Advanced(connection, services);
            await Cidr(session, connection, services);
            await Inet(session, connection, services);
            await LedgerDomain.ReferenceDomainChecks.Verify(connection);
            await DeclaredLabelChecks.Verify(connection);
            await NamedRangeChecks.Verify(settings.ConnectionString);
            await RegisteredNetworkChecks.Verify(connection);
            OptionalNetworkChecks.Verify(session);
            DriverRangeChecks.Verify(session);
            DriverRangeChecks.VerifyRaw(connection, services);
            await NativeEnums(connection, schema);
            await NativeDomains(connection, schema);
            await EmbeddedBlockQueries(session, connection, schema);
            await Elapsed(session);
            await OffsetDateTimes(connection);
            await ExecuteSql("SET TIME ZONE 'Asia/Tokyo'");
            await OffsetTimeAndLocator(session);
            await TupleIdentifiers(connection, services);
            await Lifetime(connection);
            await Catalog(connection, schema);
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
