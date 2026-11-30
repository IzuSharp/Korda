using System.Data;
using Dapper;

namespace Korda.Orm.Execution;

/// <summary>Runs row-returning commands using the original Dapper.AOT cardinality and row loops.</summary>
public static class QueryExecutionExtensions
{

    private static BoundCommand<T> Bind<T>(Query<T> query, OrmSession session, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        return SqlRenderer.RenderAndBind(query, session.Profile);
    }

    /// <summary>Renders and binds the statement before calling ToList on the resulting command.</summary>
    public static List<T> ToList<T>(this Query<T> query, OrmSession session)
        => Bind(query, session, default).ToList(session);

    /// <summary>Admits the rendered statement and returns its asynchronous ToList completion.</summary>
    public static Task<List<T>> ToListAsync<T>(this Query<T> query, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(query, session, cancellationToken).ToListAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling First on the resulting command.</summary>
    public static T First<T>(this Query<T> query, OrmSession session)
        => Bind(query, session, default).First(session);

    /// <summary>Admits the rendered statement and returns its asynchronous First completion.</summary>
    public static Task<T> FirstAsync<T>(this Query<T> query, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(query, session, cancellationToken).FirstAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling FirstOrDefault on the resulting command.</summary>
    public static T? FirstOrDefault<T>(this Query<T> query, OrmSession session)
        => Bind(query, session, default).FirstOrDefault(session);

    /// <summary>Admits the rendered statement and returns its asynchronous FirstOrDefault completion.</summary>
    public static Task<T?> FirstOrDefaultAsync<T>(this Query<T> query, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(query, session, cancellationToken).FirstOrDefaultAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling Single on the resulting command.</summary>
    public static T Single<T>(this Query<T> query, OrmSession session)
        => Bind(query, session, default).Single(session);

    /// <summary>Admits the rendered statement and returns its asynchronous Single completion.</summary>
    public static Task<T> SingleAsync<T>(this Query<T> query, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(query, session, cancellationToken).SingleAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling SingleOrDefault on the resulting command.</summary>
    public static T? SingleOrDefault<T>(this Query<T> query, OrmSession session)
        => Bind(query, session, default).SingleOrDefault(session);

    /// <summary>Admits the rendered statement and returns its asynchronous SingleOrDefault completion.</summary>
    public static Task<T?> SingleOrDefaultAsync<T>(this Query<T> query, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(query, session, cancellationToken).SingleOrDefaultAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement when the stream first moves.</summary>
    public static IAsyncEnumerable<T> StreamAsync<T>(this Query<T> query, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(session);
        return new SingleUseStream<T>(token => OpenStream(Bind(query, session, token), session, null, token), session, cancellationToken);
    }

    private static BoundCommand<T> Bind<T>(ReturningMutation<T> mutation, OrmSession session, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        return SqlRenderer.RenderAndBind(mutation, session.Profile);
    }

    /// <summary>Renders and binds the statement before calling ToList on the resulting command.</summary>
    public static List<T> ToList<T>(this ReturningMutation<T> mutation, OrmSession session)
        => Bind(mutation, session, default).ToList(session);

    /// <summary>Admits the rendered statement and returns its asynchronous ToList completion.</summary>
    public static Task<List<T>> ToListAsync<T>(this ReturningMutation<T> mutation, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(mutation, session, cancellationToken).ToListAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling First on the resulting command.</summary>
    public static T First<T>(this ReturningMutation<T> mutation, OrmSession session)
        => Bind(mutation, session, default).First(session);

    /// <summary>Admits the rendered statement and returns its asynchronous First completion.</summary>
    public static Task<T> FirstAsync<T>(this ReturningMutation<T> mutation, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(mutation, session, cancellationToken).FirstAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling FirstOrDefault on the resulting command.</summary>
    public static T? FirstOrDefault<T>(this ReturningMutation<T> mutation, OrmSession session)
        => Bind(mutation, session, default).FirstOrDefault(session);

    /// <summary>Admits the rendered statement and returns its asynchronous FirstOrDefault completion.</summary>
    public static Task<T?> FirstOrDefaultAsync<T>(this ReturningMutation<T> mutation, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(mutation, session, cancellationToken).FirstOrDefaultAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling Single on the resulting command.</summary>
    public static T Single<T>(this ReturningMutation<T> mutation, OrmSession session)
        => Bind(mutation, session, default).Single(session);

    /// <summary>Admits the rendered statement and returns its asynchronous Single completion.</summary>
    public static Task<T> SingleAsync<T>(this ReturningMutation<T> mutation, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(mutation, session, cancellationToken).SingleAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement before calling SingleOrDefault on the resulting command.</summary>
    public static T? SingleOrDefault<T>(this ReturningMutation<T> mutation, OrmSession session)
        => Bind(mutation, session, default).SingleOrDefault(session);

    /// <summary>Admits the rendered statement and returns its asynchronous SingleOrDefault completion.</summary>
    public static Task<T?> SingleOrDefaultAsync<T>(this ReturningMutation<T> mutation, OrmSession session, CancellationToken cancellationToken = default)
        => Bind(mutation, session, cancellationToken).SingleOrDefaultAsync(session, cancellationToken);

    /// <summary>Renders and binds the statement when the stream first moves.</summary>
    public static IAsyncEnumerable<T> StreamAsync<T>(this ReturningMutation<T> mutation, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(session);
        return new SingleUseStream<T>(token => OpenStream(Bind(mutation, session, token), session, null, token), session, cancellationToken);
    }

    /// <summary>Executes the bound command using its registered mapping and QueryBuffered.</summary>
    public static List<T> ToList<T>(this BoundCommand<T> command, OrmSession session)
        => Run(command, session, null, static s => s.Command.QueryBuffered(s.Arguments, s.Rows));

    /// <summary>Executes the bound command using a caller-supplied static mapping.</summary>
    public static List<T> ToList<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping)
        => Run(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)),
            static s => s.Command.QueryBuffered(s.Arguments, s.Rows));

    /// <summary>Admits the command synchronously and returns its QueryBufferedAsync completion.</summary>
    public static Task<List<T>> ToListAsync<T>(this BoundCommand<T> command, OrmSession session, CancellationToken cancellationToken = default)
        => RunAsync(command, session, null, cancellationToken,
            static (s, token) => s.Command.QueryBufferedAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Admits the command with a caller-supplied mapping and returns its completion.</summary>
    public static Task<List<T>> ToListAsync<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping,
        CancellationToken cancellationToken = default)
        => RunAsync(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)), cancellationToken,
            static (s, token) => s.Command.QueryBufferedAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the bound command using its registered mapping and QueryFirst.</summary>
    public static T First<T>(this BoundCommand<T> command, OrmSession session)
        => Run(command, session, null, static s => s.Command.QueryFirst(s.Arguments, s.Rows));

    /// <summary>Executes the bound command using a caller-supplied static mapping.</summary>
    public static T First<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping)
        => Run(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)),
            static s => s.Command.QueryFirst(s.Arguments, s.Rows));

    /// <summary>Admits the command synchronously and returns its QueryFirstAsync completion.</summary>
    public static Task<T> FirstAsync<T>(this BoundCommand<T> command, OrmSession session, CancellationToken cancellationToken = default)
        => RunAsync(command, session, null, cancellationToken,
            static (s, token) => s.Command.QueryFirstAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Admits the command with a caller-supplied mapping and returns its completion.</summary>
    public static Task<T> FirstAsync<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping,
        CancellationToken cancellationToken = default)
        => RunAsync(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)), cancellationToken,
            static (s, token) => s.Command.QueryFirstAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the bound command using its registered mapping and QueryFirstOrDefault.</summary>
    public static T? FirstOrDefault<T>(this BoundCommand<T> command, OrmSession session)
        => Run(command, session, null, static s => s.Command.QueryFirstOrDefault(s.Arguments, s.Rows));

    /// <summary>Executes the bound command using a caller-supplied static mapping.</summary>
    public static T? FirstOrDefault<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping)
        => Run(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)),
            static s => s.Command.QueryFirstOrDefault(s.Arguments, s.Rows));

    /// <summary>Admits the command synchronously and returns its QueryFirstOrDefaultAsync completion.</summary>
    public static Task<T?> FirstOrDefaultAsync<T>(this BoundCommand<T> command, OrmSession session, CancellationToken cancellationToken = default)
        => RunAsync(command, session, null, cancellationToken,
            static (s, token) => s.Command.QueryFirstOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Admits the command with a caller-supplied mapping and returns its completion.</summary>
    public static Task<T?> FirstOrDefaultAsync<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping,
        CancellationToken cancellationToken = default)
        => RunAsync(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)), cancellationToken,
            static (s, token) => s.Command.QueryFirstOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the bound command using its registered mapping and QuerySingle.</summary>
    public static T Single<T>(this BoundCommand<T> command, OrmSession session)
        => Run(command, session, null, static s => s.Command.QuerySingle(s.Arguments, s.Rows));

    /// <summary>Executes the bound command using a caller-supplied static mapping.</summary>
    public static T Single<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping)
        => Run(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)),
            static s => s.Command.QuerySingle(s.Arguments, s.Rows));

    /// <summary>Admits the command synchronously and returns its QuerySingleAsync completion.</summary>
    public static Task<T> SingleAsync<T>(this BoundCommand<T> command, OrmSession session, CancellationToken cancellationToken = default)
        => RunAsync(command, session, null, cancellationToken,
            static (s, token) => s.Command.QuerySingleAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Admits the command with a caller-supplied mapping and returns its completion.</summary>
    public static Task<T> SingleAsync<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping,
        CancellationToken cancellationToken = default)
        => RunAsync(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)), cancellationToken,
            static (s, token) => s.Command.QuerySingleAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the bound command using its registered mapping and QuerySingleOrDefault.</summary>
    public static T? SingleOrDefault<T>(this BoundCommand<T> command, OrmSession session)
        => Run(command, session, null, static s => s.Command.QuerySingleOrDefault(s.Arguments, s.Rows));

    /// <summary>Executes the bound command using a caller-supplied static mapping.</summary>
    public static T? SingleOrDefault<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping)
        => Run(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)),
            static s => s.Command.QuerySingleOrDefault(s.Arguments, s.Rows));

    /// <summary>Admits the command synchronously and returns its QuerySingleOrDefaultAsync completion.</summary>
    public static Task<T?> SingleOrDefaultAsync<T>(this BoundCommand<T> command, OrmSession session, CancellationToken cancellationToken = default)
        => RunAsync(command, session, null, cancellationToken,
            static (s, token) => s.Command.QuerySingleOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Admits the command with a caller-supplied mapping and returns its completion.</summary>
    public static Task<T?> SingleOrDefaultAsync<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping,
        CancellationToken cancellationToken = default)
        => RunAsync(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)), cancellationToken,
            static (s, token) => s.Command.QuerySingleOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Streams rows lazily through the registered mapping.</summary>
    public static IAsyncEnumerable<T> StreamAsync<T>(this BoundCommand<T> command, OrmSession session,
        CancellationToken cancellationToken = default) => Stream(command, session, null, cancellationToken);

    /// <summary>Streams rows lazily through the supplied mapping.</summary>
    public static IAsyncEnumerable<T> StreamAsync<T>(this BoundCommand<T> command, OrmSession session, CompiledMapping<T> mapping,
        CancellationToken cancellationToken = default)
        => Stream(command, session, mapping ?? throw new ArgumentNullException(nameof(mapping)), cancellationToken);

    private readonly record struct Invocation<T>(Command<BoundArguments> Command, BoundArguments Arguments, RowFactory<T> Rows);

    private static Invocation<T> Prepare<T>(BoundCommand<T> command, OrmSession session,
        CompiledMapping<T>? mapping, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        var template = command.Template;
        session.ValidateProfile(template.Profile);
        var args = new BoundArguments(template.Id, template.Parameters, command.Values);
        BoundPreflight.Validate(args, session);
        var rows = (mapping ?? Mapping<T>.Get()).Bind(template.Result, session.Services);
        var original = DapperAotExtensions.Command(session.Connection, session.Transaction, template.Sql, CommandType.Text,
            session.Options.TimeoutSeconds ?? -1, session.Services.Commands);
        session.Enter();
        if (command.TryConsume()) return new(original, args, rows);
        session.Release();
        throw OrmSession.Consumed();
    }

    private static TResult Run<T, TResult>(BoundCommand<T> command, OrmSession session,
        CompiledMapping<T>? mapping, Func<Invocation<T>, TResult> execute)
    {
        var state = Prepare(command, session, mapping, default);
        try { return execute(state); }
        finally { session.Release(); }
    }

    private static Task<TResult> RunAsync<T, TResult>(BoundCommand<T> command, OrmSession session,
        CompiledMapping<T>? mapping, CancellationToken token, Func<Invocation<T>, CancellationToken, Task<TResult>> execute)
    {
        var state = Prepare(command, session, mapping, token);
        return Completion.Await(session, state, token, execute);
    }

    private static IAsyncEnumerable<T> Stream<T>(BoundCommand<T> command, OrmSession session,
        CompiledMapping<T>? mapping, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        return new SingleUseStream<T>(ct => OpenStream(command, session, mapping, ct), session, token);
    }

    private static IAsyncEnumerator<T> OpenStream<T>(BoundCommand<T> command, OrmSession session,
        CompiledMapping<T>? mapping, CancellationToken token)
    {
        var state = Prepare(command, session, mapping, token);
        try { return state.Command.QueryUnbufferedAsync(state.Arguments, state.Rows, token).GetAsyncEnumerator(token); }
        catch { session.Release(); throw; }
    }
}

internal static class BoundPreflight
{
    internal static void Validate(BoundArguments args, OrmSession session)
    {
        Validate(args, session.Services);
        session.Services.ValidateConnection(session.Connection, session.Transaction);
    }

    internal static void Validate(BoundArguments args, ProviderServices services)
    {
        var visitor = new Validator(services);
        foreach (var occurrence in args.Occurrences) args.Values.Accept(occurrence, visitor);
    }

    private sealed class Validator(ProviderServices services) : IParameterValueVisitor
    {
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            services.ValidateParameter(type.Descriptor);
            services.ValidateValue(type, value, occurrence);
        }
    }
}

internal static class Completion
{
    internal static async Task<TResult> Await<TState, TResult>(OrmSession session, TState state, CancellationToken token,
        Func<TState, CancellationToken, Task<TResult>> execute)
    {
        try { return await execute(state, token).ConfigureAwait(false); }
        finally { session.Release(); }
    }
}
