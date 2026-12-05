using Korda.Orm.Execution;
using Npgsql;

namespace Korda.Orm.PostgreSql;

internal static class ServerProfile
{
    // Virtual transaction IDs also exist for read-only transactions that never acquire a permanent XID.
    private const string VirtualTransaction = """
        (SELECT virtualtransaction FROM pg_catalog.pg_locks
         WHERE pid = pg_catalog.pg_backend_pid() AND locktype = 'virtualxid' AND mode = 'ExclusiveLock' AND granted)
        """;

    internal static async Task<SqlProfile> ReadForCatalogAsync(NpgsqlConnection connection, CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + VirtualTransaction;
        if (await command.ExecuteScalarAsync(token).ConfigureAwait(false) is not string firstTransaction)
            throw OrmSession.Incompatible();
        // Separate commands must have different virtual transactions in autocommit.
        return await ReadAsync(connection, null, token, firstTransaction).ConfigureAwait(false);
    }

    internal static async Task<SqlProfile> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        CancellationToken token, string? previousTransaction = null)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT current_setting('server_version_num')::integer,current_setting('standard_conforming_strings')," +
            "current_database(),current_setting('max_identifier_length')::integer,current_setting('server_encoding')";
        if (previousTransaction is not null) command.CommandText += ", " + VirtualTransaction;
        await using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        if (!await reader.ReadAsync(token).ConfigureAwait(false) || reader.GetInt32(0) is < 180000 or >= 190000 ||
            reader.GetString(1) != "on" || string.IsNullOrEmpty(reader.GetString(2))) throw OrmSession.Incompatible();
        if (previousTransaction is not null && (reader.IsDBNull(5) || reader.GetString(5) == previousTransaction))
            throw OrmSession.Incompatible();
        int limit = reader.GetInt32(3);
        string encoding = reader.GetString(4);
        if (limit <= 0 || !PostgreSqlIdentifierSettings.ValidEncoding(encoding)) throw OrmSession.Incompatible();
        return PostgreSqlIdentifierSettings.Measured(PostgreSqlProfile.Create(), limit, encoding);
    }
}
