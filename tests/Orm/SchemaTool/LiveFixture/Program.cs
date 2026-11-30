using System.Data.Common;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

if (args.Length != 4 || args[3].Length != 38 || !args[3].StartsWith("korda_", StringComparison.Ordinal) ||
    !Guid.TryParseExact(args[3][6..], "N", out _)) return 2;
string secret = Environment.GetEnvironmentVariable(args[2]) ?? throw new ArgumentException();
await using DbConnection connection = args[1] switch
{
    "sqlite" => new SqliteConnection(secret), "postgresql" => new NpgsqlConnection(secret),
    "mysql" or "mariadb" => new MySqlConnection(secret), _ => throw new ArgumentException()
};
await connection.OpenAsync();
string table = args[3], parent = table + "_parent";
async Task Execute(string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    await command.ExecuteNonQueryAsync();
}
switch (args[0])
{
    case "create":
        await Execute($"CREATE TABLE {parent} (id INTEGER NOT NULL PRIMARY KEY)");
        try
        {
            var native = args[1] is "mysql" or "mariadb" ? ", choice ENUM('b','a') NOT NULL, flags SET('b','a') NOT NULL" : "";
            await Execute($"CREATE TABLE {table} (id INTEGER NOT NULL PRIMARY KEY, amount INTEGER NOT NULL DEFAULT 7, " +
                "parent_id INTEGER NOT NULL, doubled INTEGER GENERATED ALWAYS AS (amount + amount) STORED" +
                $"{native}, FOREIGN KEY (parent_id) REFERENCES {parent}(id))");
        }
        catch { await Execute($"DROP TABLE {parent}"); throw; }
        break;
    case "drop":
        try { await Execute($"DROP TABLE {table}"); }
        finally { await Execute($"DROP TABLE {parent}"); }
        break;
    default: return 2;
}
return 0;
