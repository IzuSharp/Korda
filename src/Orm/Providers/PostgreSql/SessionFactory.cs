using System.Data;
using Korda.Orm.Execution;
using Npgsql;

namespace Korda.Orm.PostgreSql;

/// <summary>Creates sessions on a verified PostgreSQL 18 connection.</summary>
public static class PostgreSqlSession
{
    /// <summary>Acquires and owns one connection from the caller's data source.</summary>
    public static async Task<OrmSession> OpenAsync(NpgsqlDataSource dataSource, CommandOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        cancellationToken.ThrowIfCancellationRequested();
        var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var profile = await ServerProfile.ReadAsync(connection, null, cancellationToken).ConfigureAwait(false);
            return OrmSession.Own(connection, profile, new PostgreSqlServices(profile, PostgreSqlServices.DefaultCodecs), options);
        }
        catch (Exception error)
        {
            try { await connection.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanup) { CommandInitialization.RecordCleanup(error, cleanup); }
            throw;
        }
    }

    /// <summary>Verifies and borrows an open connection and optional caller-owned transaction.</summary>
    public static async Task<OrmSession> BorrowAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (connection?.State != ConnectionState.Open || transaction is not null && transaction.Connection != connection)
            throw OrmSession.Incompatible();
        var profile = await ServerProfile.ReadAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
        return OrmSession.Borrow(connection, profile, new PostgreSqlServices(profile, PostgreSqlServices.DefaultCodecs), transaction, options);
    }
}
