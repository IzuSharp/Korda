using System.Globalization;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.PostgreSql;
using Npgsql;

internal static partial class Program
{
    private static async Task IdentifierProfiles(NpgsqlConnection admin, string settings)
    {
        var disconnected = PostgreSqlProfile.Create();
        foreach (var settingsPair in new[] {
            disconnected.Settings.Add("max_identifier_length", "63"),
            disconnected.Settings.Add("server_encoding", "UTF8"),
            disconnected.Settings.Add("max_identifier_length", "0").Add("server_encoding", "UTF8"),
            disconnected.Settings.Add("max_identifier_length", "63").Add("server_encoding", "SHIFT_JIS_2004") })
        {
            try { _ = new PostgreSqlServices(disconnected with { Settings = settingsPair }, PostgreSqlServices.DefaultCodecs); }
            catch (KordaOrmException error) when (error.Code == "KORM-EXEC-001") { continue; }
            throw new Exception("PostgreSQL accepted an incomplete or invalid identifier profile.");
        }
        string suffix = Guid.NewGuid().ToString("N");
        string role = "identifier_reader_" + suffix;
        await Execute(admin, $"CREATE ROLE {role} NOSUPERUSER NOCREATEDB NOCREATEROLE");
        try
        {
            foreach (string charset in new[] { "UTF8", "LATIN1" })
            {
                string db = "ident_" + charset.ToLowerInvariant() + "_" + suffix;
                await Execute(admin, $"CREATE DATABASE {db} TEMPLATE template0 ENCODING '{charset}' LC_COLLATE 'C' LC_CTYPE 'C' LOCALE_PROVIDER libc");
                try
                {
                    var connectionString = new NpgsqlConnectionStringBuilder(settings) { Database = db, Pooling = false };
                    await using var source = new NpgsqlSlimDataSourceBuilder(connectionString.ConnectionString).EnableTransportSecurity().Build();
                    await using var connection = await source.OpenConnectionAsync();
                    await Execute(connection, "SET ROLE " + role);
                    await using var facts = connection.CreateCommand();
                    facts.CommandText = "SELECT current_setting('max_identifier_length')::integer";
                    int limit = (int)(await facts.ExecuteScalarAsync())!;
                    await using var session = await PostgreSqlSession.BorrowAsync(connection);
                    var standard = PostgreSqlProfile.Create();
                    var measured = limit == 63 && charset == "UTF8" ? standard : standard with
                    {
                        Settings = standard.Settings.Add("max_identifier_length", limit.ToString(CultureInfo.InvariantCulture))
                            .Add("server_encoding", charset)
                    };
                    Check(OrmSession.MatchesCompiledProfile(session, measured));
                    Check(OrmSession.MatchesCompiledProfile(session, standard) == (limit == 63 && charset == "UTF8"));

                    string prefix = new string('x', limit - 2) + "é";
                    await ProtectedIdentifierKey(connection, session, prefix, charset == "UTF8");
                    var table = Table.Define(new(["identifier_check"]));
                    var left = table.Column(prefix + "a", SqlTypes.Int64);
                    var right = table.Column(prefix + "b", SqlTypes.Int64);
                    var insert = Sql.InsertInto(table, left, right)
                        .Values(Sql.Literal(7L, SqlTypes.Int64), Sql.Literal(11L, SqlTypes.Int64));
                    if (charset == "UTF8")
                    {
                        try { SqlRenderer.Render(insert, measured); }
                        catch (KordaOrmException error) when (error.Code == "KORM-QUERY-002") { continue; }
                        throw new Exception("Expected the PostgreSQL duplicate-target diagnostic.");
                    }
                    await Execute(connection, $"CREATE TEMP TABLE identifier_check (\"{prefix}a\" bigint, \"{prefix}b\" bigint)");
                    Check(await insert.ExecuteAsync(session) == 1);
                    var projection = Sql.Select(left, right).From(table);
                    await using var read = connection.CreateCommand();
                    read.CommandText = SqlRenderer.Render(projection, measured).Sql;
                    await using var reader = await read.ExecuteReaderAsync();
                    Check(await reader.ReadAsync() && reader.GetInt64(0) == 7 && reader.GetInt64(1) == 11);
                }
                finally { await Execute(admin, "DROP DATABASE " + db); }
            }
        }
        finally { await Execute(admin, "DROP ROLE " + role); }
    }
}
