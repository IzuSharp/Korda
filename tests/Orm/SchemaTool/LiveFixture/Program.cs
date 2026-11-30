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
using var command = connection.CreateCommand();
command.CommandText = args[0] switch
{
    "create" when args[1] is "mysql" or "mariadb" => $"CREATE TABLE {args[3]} (id INTEGER NOT NULL PRIMARY KEY, amount INTEGER NOT NULL DEFAULT 7, choice ENUM('b','a') NOT NULL, flags SET('b','a') NOT NULL)",
    "create" => $"CREATE TABLE {args[3]} (id INTEGER NOT NULL PRIMARY KEY, amount INTEGER NOT NULL DEFAULT 7)",
    "drop" => $"DROP TABLE {args[3]}", _ => throw new ArgumentException()
};
await command.ExecuteNonQueryAsync();
return 0;
