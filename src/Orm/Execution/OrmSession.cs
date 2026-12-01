using System.Data.Common;
using System.Runtime.CompilerServices;

namespace Korda.Orm.Execution;

/// <summary>A connection and its immutable execution policy, admitting one operation at a time.</summary>
public sealed class OrmSession : IAsyncDisposable
{
    private readonly bool owned;
    private readonly InvocationLease lease = new();
    internal DbConnection Connection { get; }
    internal DbTransaction? Transaction { get; }
    internal ProviderServices Services { get; }
    internal SqlProfile Profile { get; }
    internal CommandOptions Options { get; }
    private readonly ConditionalWeakTable<object, object> prepared = new();
    private readonly object metadataLock = new();

    private OrmSession(DbConnection connection, SqlProfile profile, ProviderServices services, DbTransaction? transaction,
        CommandOptions? options, bool owned)
    {
        ExecutionArgument.NotNull(connection);
        ExecutionArgument.NotNull(profile);
        ExecutionArgument.NotNull(services);
        Connection = connection;
        Transaction = transaction;
        Profile = profile;
        Services = services;
        Options = options ?? new();
        this.owned = owned;
        ValidateProfile(profile);
        services.ValidateConnection(connection, transaction);
    }

    /// <summary>Borrows a connection and optional caller-owned transaction.</summary>
    public static OrmSession Borrow(DbConnection connection, SqlProfile profile, ProviderServices services,
        DbTransaction? transaction = null, CommandOptions? options = null) => new(connection, profile, services, transaction, options, false);

    /// <summary>Owns a connection and disposes it when the idle session is disposed.</summary>
    public static OrmSession Own(DbConnection connection, SqlProfile profile, ProviderServices services,
        CommandOptions? options = null) => new(connection, profile, services, null, options, true);

    /// <summary>Checks whether a compiled candidate matches the session metadata and provider dialect rules.</summary>
    public static bool MatchesCompiledProfile(OrmSession? session, SqlProfile candidate) =>
        session?.Profile is { Rules: { } rules } actual &&
        actual.Equals(candidate) && ReferenceEquals(rules, candidate.Rules);

    internal void Before(CancellationToken token)
    {
        lease.CheckDisposed();
        token.ThrowIfCancellationRequested();
    }

    internal void ValidateProfile(SqlProfile profile)
    {
        if (!Profile.Equals(profile) || !Services.Profile.Equals(profile) ||
            (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            (profile.Settings.GetValueOrDefault("command_transport") != "mysqlconnector.text" ||
             profile.Settings.GetValueOrDefault("rules_version") != "0.3.0" || Services.Commands.CanPrepare)))
            throw Incompatible();
    }

    internal void CheckRequirement(StatementSessionRequirement requirement)
    {
        if (requirement == StatementSessionRequirement.None) return;
        if (Transaction is null || requirement == StatementSessionRequirement.DriverOnly ||
            requirement == StatementSessionRequirement.CallerSavepoints && !Services.Capabilities.Savepoints)
            throw Incompatible();
    }

    internal TEntry Prepare<TEntry>(object plan, Func<ProviderServices, TEntry> create) where TEntry : class
    {
        lock (metadataLock)
        {
            lease.CheckDisposed();
            if (prepared.TryGetValue(plan, out var value)) return (TEntry)value;
            var entry = create(Services);
            prepared.Add(plan, entry);
            return entry;
        }
    }

    internal void Enter() => lease.Enter();
    internal void Release() => lease.Release();

    /// <summary>Disposes an idle session. Borrowed connections and caller transactions retain their ownership.</summary>
    public ValueTask DisposeAsync()
    {
        if (!lease.Dispose()) return default;
        lock (metadataLock) prepared.Clear();
        return owned ? Connection.DisposeAsync() : default;
    }

    internal static KordaOrmException Incompatible() => new("KORM-EXEC-001", "Execute",
        "Execution profile, provider, transaction, or timeout is incompatible with this invocation.");
    internal static KordaOrmException Consumed() => new("KORM-EXEC-006", "Execute",
        "This bound invocation has already been consumed. Bind the template again.");
}

internal static class ExecutionArgument
{
    internal static T NotNull<T>(T? value, string code = "KORM-EXEC-001",
        [CallerArgumentExpression(nameof(value))] string? parameter = null) where T : class
        => value ?? throw new ArgumentNullException(parameter) { Data = { ["KordaCode"] = code } };
}
