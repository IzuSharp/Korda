using System.Data;
using System.Data.Common;
using Dapper;

namespace Korda.Orm.Execution;

/// <summary>Executes unchanged SQL text using captured parameters and static row mappings.</summary>
public static partial class RawExecutionExtensions
{
    /// <summary>Freezes a text command for later execution or batching.</summary>
    public static ExecutionCommand Command(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Create(session, sql, parameters, options, CommandType.Text, default);

    /// <summary>Freezes a named stored procedure call and its explicit parameter directions.</summary>
    public static ExecutionCommand Procedure(this OrmSession session, string name, RawParameters? parameters = null, CommandOptions? options = null)
        => Create(session, name, parameters, options, CommandType.StoredProcedure, default);

    /// <summary>Executes a text command and returns its affected row count.</summary>
    public static int Execute(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => session.Command(sql, parameters, options).Execute(session);

    /// <summary>Executes a text command asynchronously with synchronous argument capture.</summary>
    public static Task<int> ExecuteAsync(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => Create(session, sql, parameters, options, CommandType.Text, cancellationToken).ExecuteAsync(session, cancellationToken);

    private static RawParameters Capture(OrmSession session, string sql, object? parameters, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        token.ThrowIfCancellationRequested();
        return RawParameterBindings.Capture(parameters);
    }

    private static ExecutionCommand Create(OrmSession session, string sql, object? parameters, CommandOptions? options,
        CommandType kind, CancellationToken token)
    {
        var bag = Capture(session, sql, parameters, token);
        return new(sql, session.Profile, kind, options ?? session.Options, new RawInvocation(bag), ExecutionResultContract.UnknownRaw);
    }

    private sealed record QueryState<T>(Command<RawParameters> Command, RawParameters Bag, RowFactory<T> Rows);
    private static QueryState<T> Prepare<T>(OrmSession session, string sql, RawParameters bag, CommandOptions? options, bool scalar)
    {
        var services = session.Services;
        session.ValidateProfile(session.Profile);
        services.ValidateConnection(session.Connection, session.Transaction);
        new RawInvocation(bag).Preflight(services, CommandType.Text);
        RowFactory<T> rows = scalar ? new FirstCell<T>(services) : Mapping<T>.Get().BindRaw(services);
        var command = DapperAotExtensions.Command(session.Connection, session.Transaction, sql, CommandType.Text,
            options?.TimeoutSeconds ?? session.Options.TimeoutSeconds ?? -1, new RawCommandFactory(services));
        return new(command, bag, rows);
    }

    private sealed class FirstCell<T> : RowFactory<T>
    {
        private readonly ProviderServices services;
        internal FirstCell(ProviderServices services)
        {
            if (BuiltInMapping<T>.Instance is not ScalarCompiledMapping<T>) throw ProviderCodecCatalog.Mismatch("", 0);
            this.services = services;
        }
        public override object Tokenize(DbDataReader reader, Span<int> tokens, int columnOffset)
            => services.BindRawReader<T>(reader, 0, new(0, reader.GetName(0), typeof(T), default(T) is null));
        public override T Read(DbDataReader reader, ReadOnlySpan<int> tokens, int columnOffset, object? state)
            => ((Func<DbDataReader, int, T>)state!)(reader, 0);
    }

    private static TResult Run<T, TResult>(OrmSession session, string sql, object? parameters, CommandOptions? options,
        Func<QueryState<T>, TResult> read, bool scalar = false)
    {
        var state = Prepare<T>(session, sql, Capture(session, sql, parameters, default), options, scalar);
        session.Enter();
        try { return read(state); }
        finally { session.Release(); }
    }

    private static Task<TResult> RunAsync<T, TResult>(OrmSession session, string sql, object? parameters, CommandOptions? options,
        CancellationToken token, Func<QueryState<T>, CancellationToken, Task<TResult>> read, bool scalar = false)
    {
        var state = Prepare<T>(session, sql, Capture(session, sql, parameters, token), options, scalar);
        session.Enter();
        return Completion.Await(session, state, token, read);
    }

    /// <summary>Captures parameters now and streams mapped rows on the first move.</summary>
    public static IAsyncEnumerable<T> StreamAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
    {
        var bag = Capture(session, sql, parameters, cancellationToken);
        return new SingleUseStream<T>(token =>
        {
            session.Before(token);
            var state = Prepare<T>(session, sql, bag, options, false);
            session.Enter();
            try { return state.Command.QueryUnbufferedAsync(bag, state.Rows, token).GetAsyncEnumerator(token); }
            catch { session.Release(); throw; }
        }, session, cancellationToken);
    }

    /// <summary>Captures parameters now and borrows the session while enumerating rows.</summary>
    public static IEnumerable<T> Stream<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
    {
        var bag = Capture(session, sql, parameters, default);
        int claimed = 0;
        return Enumerate();
        IEnumerable<T> Enumerate()
        {
            if (Interlocked.Exchange(ref claimed, 1) != 0) throw new KordaOrmException("KORM-EXEC-004", "Stream", "The stream was already consumed.");
            session.Before(default);
            var state = Prepare<T>(session, sql, bag, options, false);
            session.Enter();
            try { foreach (var row in state.Command.QueryUnbuffered(bag, state.Rows)) yield return row; }
            finally { session.Release(); }
        }
    }

    /// <summary>Maps the result of a text command using QueryBuffered.</summary>
    public static List<T> Query<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Run<T, List<T>>(session, sql, parameters, options, static s => s.Command.QueryBuffered(s.Bag, s.Rows));

    /// <summary>Maps the asynchronous result of a text command using QueryBufferedAsync.</summary>
    public static Task<List<T>> QueryAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => RunAsync<T, List<T>>(session, sql, parameters, options, cancellationToken,
            static (s, token) => s.Command.QueryBufferedAsync(s.Bag, s.Rows, cancellationToken: token));

    /// <summary>Maps the result of a text command using QueryFirst.</summary>
    public static T QueryFirst<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Run<T, T>(session, sql, parameters, options, static s => s.Command.QueryFirst(s.Bag, s.Rows));

    /// <summary>Maps the asynchronous result of a text command using QueryFirstAsync.</summary>
    public static Task<T> QueryFirstAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => RunAsync<T, T>(session, sql, parameters, options, cancellationToken,
            static (s, token) => s.Command.QueryFirstAsync(s.Bag, s.Rows, cancellationToken: token));

    /// <summary>Maps the result of a text command using QueryFirstOrDefault.</summary>
    public static T? QueryFirstOrDefault<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Run<T, T?>(session, sql, parameters, options, static s => s.Command.QueryFirstOrDefault(s.Bag, s.Rows));

    /// <summary>Maps the asynchronous result of a text command using QueryFirstOrDefaultAsync.</summary>
    public static Task<T?> QueryFirstOrDefaultAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => RunAsync<T, T?>(session, sql, parameters, options, cancellationToken,
            static (s, token) => s.Command.QueryFirstOrDefaultAsync(s.Bag, s.Rows, cancellationToken: token));

    /// <summary>Maps the result of a text command using QuerySingle.</summary>
    public static T QuerySingle<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Run<T, T>(session, sql, parameters, options, static s => s.Command.QuerySingle(s.Bag, s.Rows));

    /// <summary>Maps the asynchronous result of a text command using QuerySingleAsync.</summary>
    public static Task<T> QuerySingleAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => RunAsync<T, T>(session, sql, parameters, options, cancellationToken,
            static (s, token) => s.Command.QuerySingleAsync(s.Bag, s.Rows, cancellationToken: token));

    /// <summary>Maps the result of a text command using QuerySingleOrDefault.</summary>
    public static T? QuerySingleOrDefault<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Run<T, T?>(session, sql, parameters, options, static s => s.Command.QuerySingleOrDefault(s.Bag, s.Rows));

    /// <summary>Maps the asynchronous result of a text command using QuerySingleOrDefaultAsync.</summary>
    public static Task<T?> QuerySingleOrDefaultAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => RunAsync<T, T?>(session, sql, parameters, options, cancellationToken,
            static (s, token) => s.Command.QuerySingleOrDefaultAsync(s.Bag, s.Rows, cancellationToken: token));

    /// <summary>Maps the result of a text command using QueryFirstOrDefault.</summary>
    public static T? ExecuteScalar<T>(this OrmSession session, string sql, object? parameters = null, CommandOptions? options = null)
        => Run<T, T?>(session, sql, parameters, options, static s => s.Command.QueryFirstOrDefault(s.Bag, s.Rows), scalar: true);

    /// <summary>Maps the asynchronous result of a text command using QueryFirstOrDefaultAsync.</summary>
    public static Task<T?> ExecuteScalarAsync<T>(this OrmSession session, string sql, object? parameters = null,
        CommandOptions? options = null, CancellationToken cancellationToken = default)
        => RunAsync<T, T?>(session, sql, parameters, options, cancellationToken,
            static (s, token) => s.Command.QueryFirstOrDefaultAsync(s.Bag, s.Rows, cancellationToken: token), scalar: true);
}
