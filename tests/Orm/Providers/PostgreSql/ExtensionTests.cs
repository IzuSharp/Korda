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
}
