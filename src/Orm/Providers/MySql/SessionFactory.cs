using Korda.Orm.Execution;
using MySqlConnector;

namespace Korda.Orm.MySql;

/// <summary>Verifies an explicitly selected MySQL or MariaDB server and its client conversion settings.</summary>
public static class MySqlSession
{
    /// <summary>Acquires a connection from a caller-owned source and transfers its ownership to the session.</summary>
    public static async Task<OrmSession> OpenAsync(MySqlDataSource dataSource, DatabaseFamily family,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
    {
        ServerProfile.RequireFamily(family);
        ExecutionArgument.NotNull(dataSource);
        cancellationToken.ThrowIfCancellationRequested();
        var connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var verified = await ServerProfile.ReadAsync(connection, family, null, options, cancellationToken).ConfigureAwait(false);
            return OrmSession.Own(connection, verified.Profile, new MySqlServices(verified.Profile,
                MySqlServices.DefaultCodecs(family)), options);
        }
        catch (Exception primary)
        {
            try { await connection.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanup) { CommandInitialization.RecordCleanup(primary, cleanup); }
            throw;
        }
    }

    /// <summary>Borrows an open connection and its optional caller-owned transaction.</summary>
    public static async Task<OrmSession> BorrowAsync(MySqlConnection connection, DatabaseFamily family,
        MySqlTransaction? transaction = null, CommandOptions? options = null, CancellationToken cancellationToken = default)
    {
        ExecutionArgument.NotNull(connection);
        var verified = await ServerProfile.ReadAsync(connection, family, transaction, options, cancellationToken).ConfigureAwait(false);
        return OrmSession.Borrow(connection, verified.Profile, new MySqlServices(verified.Profile,
            MySqlServices.DefaultCodecs(family)), transaction, options);
    }
}
