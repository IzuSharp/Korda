using Korda.Orm.Execution;
using Npgsql;

namespace Korda.Orm.PostgreSql;

internal static class ServerProfile
{
    internal static async Task<SqlProfile> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT current_setting('server_version_num')::integer,current_setting('standard_conforming_strings')," +
            "current_database(),current_setting('max_identifier_length')::integer,current_setting('server_encoding')";
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        if (!await reader.ReadAsync(token).ConfigureAwait(false) || reader.GetInt32(0) is < 180000 or >= 190000 ||
            reader.GetString(1) != "on" || string.IsNullOrEmpty(reader.GetString(2))) throw OrmSession.Incompatible();
        int limit = reader.GetInt32(3);
        string encoding = reader.GetString(4);
        if (limit <= 0 || !PostgreSqlIdentifierSettings.ValidEncoding(encoding)) throw OrmSession.Incompatible();
        return PostgreSqlIdentifierSettings.Measured(PostgreSqlProfile.Create(), limit, encoding);
    }
}
