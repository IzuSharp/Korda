using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task ExtensionDatabase(NpgsqlConnection admin, string settings)
    {
        string name = "korda_orm_extensions_" + Guid.NewGuid().ToString("N");
        await Execute(admin, $"CREATE DATABASE {name} TEMPLATE template0");
        try
        {
            var target = new NpgsqlConnectionStringBuilder(settings) { Database = name, Pooling = false };
            await using var source = new NpgsqlSlimDataSourceBuilder(target.ConnectionString).EnableTransportSecurity().Build();
            await using var connection = await source.OpenConnectionAsync();
            await Execute(connection, "CREATE EXTENSION citext; CREATE EXTENSION hstore; CREATE EXTENSION ltree");
            await using var check = connection.CreateCommand();
            check.CommandText = """
                SELECT 'MiXeD'::citext = 'mixed'::citext
                    AND 'root'::ltree @> 'root.leaf'::ltree
                    AND ('present=>NULL'::hstore ? 'present')
                    AND ('present=>NULL'::hstore -> 'present') IS NULL
                """;
            Check(await check.ExecuteScalarAsync() is true);
            await ExtensionCodecs(target.ConnectionString);
        }
        finally
        {
            await Execute(admin, $"DROP DATABASE {name}");
        }

        static async Task Execute(NpgsqlConnection conn, string text)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = text;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static async Task ExtensionCodecs(string settings)
    {
        // Build after CREATE EXTENSION so the caller's binary mappings know these database-local OIDs.
        await using var source = new NpgsqlSlimDataSourceBuilder(settings).EnableTransportSecurity().EnableLTree().Build();
        await using var conn = await source.OpenConnectionAsync();
        await using var session = await PostgreSqlSession.BorrowAsync(conn);
        var services = new PostgreSqlServices(PostgreSqlProfile.Create(), PostgreSqlServices.DefaultCodecs);
        var ci = AdvancedTypeCatalog.Citext;
        var path = AdvancedTypeCatalog.Ltree;
        var bag = AdvancedTypeCatalog.Hstore;
        var entries = ImmutableDictionary<string,string?>.Empty.WithComparers(StringComparer.Ordinal)
            .Add("Key", "l'île").Add("key", null).Add("empty", "");
        await using (var namespaceCheck = conn.CreateCommand())
        {
            namespaceCheck.CommandText = "CREATE SCHEMA shadow; CREATE DOMAIN shadow.citext AS text; SET search_path TO shadow, public";
            await namespaceCheck.ExecuteNonQueryAsync();
        }
        Check(await Sql.Select(ci.Value("MiXeD")).SingleAsync(session) == "MiXeD");
        Check(await Sql.Select(ci.Value("MiXeD")).Where(ci.Value("MiXeD").Eq(ci.Value("mixed"))).SingleAsync(session) == "MiXeD");
        Check(await Sql.Select(path.Value("Root.Leaf")).SingleAsync(session) == "Root.Leaf");
        Check(await Sql.Select(path.Value("")).SingleAsync(session) == "");
        var returned = await Sql.Select(bag.Value(entries)).SingleAsync(session);
        Check(returned.Count == 3 && returned["Key"] == "l'île" && returned["key"] is null && returned["empty"] == "");
        Check((await Sql.Select(bag.Value(entries.Clear())).SingleAsync(session)).IsEmpty);
        await RoundTrip(conn, services, bag.Type.AsNullableReference(), null);
        var input = Sql.Value(Sql.Json("""{"mixed":"MiXeD","path":"Root.Leaf","entries":"Key=>NULL, key=>lower"}"""));
        var ciValue = Sql.JsonValue(input, Sql.Literal("$.mixed")).Returning(ci.Type);
        var ciQuery = Sql.JsonQuery(input, Sql.Literal("$.mixed")).Returning(ci.Type);
        Check(await Sql.Select(ciValue).SingleAsync(session) == "MiXeD");
        Check(await Sql.Select(ciQuery).SingleAsync(session) == "\"MiXeD\"");
        Check(await Sql.Select(ciValue).Where(ciValue.Eq(ci.Value("mixed"))).SingleAsync(session) == "MiXeD");
        var pathValue = Sql.JsonValue(input, Sql.Literal("$.path")).Returning(path.Type);
        var pathQuery = Sql.JsonQuery(input, Sql.Literal("$.path")).Returning(path.Type.AsNullableReference()).NullOnError();
        Check(await Sql.Select(pathValue).SingleAsync(session) == "Root.Leaf" && await Sql.Select(pathQuery).SingleAsync(session) is null);
        var bagValue = Sql.JsonValue(input, Sql.Literal("$.entries")).Returning(bag.Type);
        var bagQuery = Sql.JsonQuery(input, Sql.Literal("$.entries")).Returning(bag.Type).DefaultOnError(bag.Value(entries));
        var readBag = await Sql.Select(bagValue).SingleAsync(session);
        var fallbackBag = await Sql.Select(bagQuery).SingleAsync(session);
        Check(readBag.Count == 2 && readBag["Key"] is null && readBag["key"] == "lower" &&
            fallbackBag.Count == 3 && fallbackBag["Key"] == "l'île" && fallbackBag["key"] is null);

        await using (var setup = conn.CreateCommand())
        {
            setup.CommandText = """
                CREATE TEMP TABLE extension_defaults (document json, fallback public.hstore);
                INSERT INTO extension_defaults VALUES ('{}','empty=>NULL'), ('{"v":"bad"}','error=>selected'),
                    (NULL,'unused=>no')
                """;
            await setup.ExecuteNonQueryAsync();
        }
        var rows = Table.Define(Sql.Name("extension_defaults"));
        var document = rows.Column("document", Sql.GetDataType<JsonText?>());
        var rowDefault = rows.Column("fallback", bag.Type.AsNullableReference());
        var rowResult = Sql.JsonValue(document, Sql.Literal("$.v")).Returning(bag.Type.AsNullableReference())
            .DefaultOnEmpty(rowDefault).DefaultOnError(rowDefault);
        var results = await Sql.Select(rowResult).From(rows).ToListAsync(session);
        Check(results.Count == 3 && results.Count(item => item is null) == 1 &&
            results.Count(item => item?.ContainsKey("empty") == true && item["empty"] is null) == 1 &&
            results.Count(item => item?.TryGetValue("error", out var value) == true && value == "selected") == 1);

        var invalid = entries.Add("bad\0key", "value");
        try { await Sql.Select(bag.Value(invalid)).SingleAsync(session); throw new Exception("Invalid hstore key dispatched."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        var unknown = Sql.PostgresType<string>(PostgresTypeFamily.Citext, Sql.Name("shadow","citext"), ci.CodecId, text => text);
        try { await Sql.Select(unknown.Value("text")).SingleAsync(session); throw new Exception("A different qualified type used the public extension codec."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        try
        {
            SqlRenderer.Render(Sql.Select(Sql.JsonValue(input, Sql.Literal("$.mixed")).Returning(unknown.Type)), PostgreSqlProfile.Create());
            throw new InvalidOperationException("The public extension result accepted a shadow type from another schema.");
        }
        catch (KordaOrmException error) when (error.Operation == "json.returning.type") { }
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """SELECT 'Upper'::public.citext, 'Root.Child'::public.ltree, '"Mixed" => NULL'::public.hstore, 'plain'::text""";
        await using var data = await cmd.ExecuteReaderAsync();
        Check(await data.ReadAsync() && data.GetPostgresType(0).Namespace == "public" &&
            data.GetPostgresType(0).InternalName == "citext" && data.GetPostgresType(1).InternalName == "ltree" &&
            data.GetPostgresType(2).InternalName == "hstore");
        var ciReader = services.BindReader<string>(ci.Type.Descriptor, ci.CodecId);
        Check(ciReader(data, 0) == "Upper");
        Check(services.BindRawReader<string>(data, 1, new(1, "path", typeof(string), false))(data, 1) == "Root.Child");
        Check(services.BindRawDynamicReader(data, 2)(data, 2) is DynamicCell<ImmutableDictionary<string,string?>> cell &&
            cell.Value.ContainsKey("Mixed") && cell.Value["Mixed"] is null);
        foreach (var ordinal in new[] { 1, 3 })
        {
            try { ciReader(data, ordinal); throw new Exception("A different physical type was accepted as citext."); }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        }
    }

}
