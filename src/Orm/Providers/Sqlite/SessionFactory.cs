using System.Data;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

/// <summary>Creates sessions with an explicitly verified SQLite connection profile.</summary>
public static class SqliteSession
{
    /// <summary>Opens and owns a connection, disabling SQLite double-quoted string literals.</summary>
    public static Task<OrmSession> OpenAsync(string connectionString, CommandOptions? options = null,
        CancellationToken cancellationToken = default) => OpenAsync(connectionString, options, cancellationToken, false);

    /// <summary>Opens a verified session and optionally requires SQLite's ENABLE_MATH_FUNCTIONS build option.</summary>
    public static async Task<OrmSession> OpenAsync(string connectionString, CommandOptions? options,
        CancellationToken cancellationToken, bool enableMathFunctions)
    {
        ArgumentNullException.ThrowIfNull(connectionString);
        cancellationToken.ThrowIfCancellationRequested();
        var connection = new SqliteConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var profile = ServerProfile.Verify(connection, null, true, enableMathFunctions ? "1" : null, cancellationToken);
            return OrmSession.Own(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs), options);
        }
        catch (Exception error)
        {
            try { await connection.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanup) { CommandInitialization.RecordCleanup(error, cleanup); }
            throw;
        }
    }

    /// <summary>Borrows an open connection with DQS disabled and an optional active transaction.</summary>
    public static Task<OrmSession> BorrowAsync(SqliteConnection connection, SqliteTransaction? transaction = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default) =>
        BorrowAsync(connection, transaction, options, cancellationToken, false);

    /// <summary>Borrows a verified connection and optionally requires SQLite's ENABLE_MATH_FUNCTIONS build option.</summary>
    public static Task<OrmSession> BorrowAsync(SqliteConnection connection, SqliteTransaction? transaction,
        CommandOptions? options, CancellationToken cancellationToken, bool enableMathFunctions)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (connection?.State != ConnectionState.Open || transaction is not null && transaction.Connection != connection)
            throw OrmSession.Incompatible();
        var profile = ServerProfile.Verify(connection, transaction, false, enableMathFunctions ? "1" : null, cancellationToken);
        return Task.FromResult(OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs),
            transaction, options));
    }
}
