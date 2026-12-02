using System.Data;
using Dapper;

namespace Korda.Orm.Execution;

/// <summary>An immutable compiled SQL query, its argument validator and its closed row-mapping policy.</summary>
public sealed class CompiledQuery<TArgs, TResult> where TArgs : struct
{
    private readonly RenderedTemplate<TResult> template;
    private readonly CompiledArgumentValidator<TArgs> validateArguments;
    private readonly Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory;
    private readonly CompiledMapping<TResult>? mapping;
    private object? explicitFactoryKey;
    private int RenderRelationCount { get; init; }

    /// <summary>Stores reusable query metadata. The plan retains no captured invocation values.</summary>
    public CompiledQuery(RenderedTemplate<TResult> template, CompiledArgumentValidator<TArgs> validateArguments,
        Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory, CompiledMapping<TResult>? mapping = null)
    {
        this.template = ExecutionArgument.NotNull(template);
        this.validateArguments = ExecutionArgument.NotNull(validateArguments);
        this.createFactory = ExecutionArgument.NotNull(createFactory);
        this.mapping = mapping;
    }

    /// <summary>Creates a compiled query that preserves relation identities allocated by the selected profile during rendering.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static CompiledQuery<TArgs, TResult> ForRenderedRelations(RenderedTemplate<TResult> template,
        CompiledArgumentValidator<TArgs> validateArguments, Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory,
        int relationCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(relationCount);
        return new(template, validateArguments, createFactory) { RenderRelationCount = relationCount };
    }

    private CompiledPreparedEntry<TArgs, TResult> PrepareMetadata(ProviderServices services)
        => new(createFactory(services), (mapping ?? Mapping<TResult>.Get(services, template.Result)).Bind(template.Result, services));

    private CompiledInvocation<TArgs, TResult> Prepare(OrmSession session, in TArgs args, CancellationToken token,
        CompiledMapping<TResult>? explicitMapping = null)
    {
        ExecutionArgument.NotNull(session);
        session.Before(token);
        if (RenderRelationCount != 0) RelationId.Reserve(RenderRelationCount);
        session.ValidateProfile(template.Profile);
        validateArguments(args);
        CompiledArgumentFactory<TArgs> factory;
        RowFactory<TResult> rows;
        if (explicitMapping is null)
        {
            var prepared = session.Prepare(this, PrepareMetadata);
            factory = prepared.Factory;
            factory.Validate(args);
            rows = prepared.Rows;
        }
        else
        {
            // Bind is caller code and runs once per ordinary invocation. Only the closed writer factory is shared.
            factory = session.Prepare(LazyInitializer.EnsureInitialized(ref explicitFactoryKey), createFactory);
            factory.Validate(args);
            rows = explicitMapping.Bind(template.Result, session.Services);
        }
        session.Services.ValidateConnection(session.Connection, session.Transaction);
        var command = DapperAotExtensions.Command(session.Connection, session.Transaction, template.Sql, CommandType.Text,
            session.Options.TimeoutSeconds ?? -1, factory);
        session.Enter();
        return new(command, args, rows);
    }

    private T Run<T>(OrmSession session, in TArgs args, Func<CompiledInvocation<TArgs, TResult>, T> execute,
        CompiledMapping<TResult>? mappingOverride = null)
    {
        var state = Prepare(session, args, default, mappingOverride);
        try { return execute(state); }
        finally { session.Release(); }
    }

    private Task<T> RunAsync<T>(OrmSession session, in TArgs args, CancellationToken token,
        Func<CompiledInvocation<TArgs, TResult>, CancellationToken, Task<T>> execute, CompiledMapping<TResult>? mappingOverride = null)
    {
        var state = Prepare(session, args, token, mappingOverride);
        return Completion.Await(session, state, token, execute);
    }

    /// <summary>Runs the original Dapper.AOT QueryBuffered operation with the captured arguments.</summary>
    public List<TResult> ToList(OrmSession session, in TArgs args)
        => Run(session, args, static s => s.Command.QueryBuffered(s.Arguments, s.Rows));

    /// <summary>Admits synchronously and returns the original QueryBufferedAsync completion.</summary>
    public Task<List<TResult>> ToListAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QueryBufferedAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Runs the original Dapper.AOT QueryFirst operation with the captured arguments.</summary>
    public TResult First(OrmSession session, in TArgs args)
        => Run(session, args, static s => s.Command.QueryFirst(s.Arguments, s.Rows));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public TResult First(OrmSession session, in TArgs args, CompiledMapping<TResult> mapping)
        => Run(session, args, static s => s.Command.QueryFirst(s.Arguments, s.Rows), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Admits synchronously and returns the original QueryFirstAsync completion.</summary>
    public Task<TResult> FirstAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QueryFirstAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public Task<TResult> FirstAsync(OrmSession session, TArgs args, CompiledMapping<TResult> mapping, CancellationToken cancellationToken)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QueryFirstAsync(s.Arguments, s.Rows, cancellationToken: token), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Runs the original Dapper.AOT QueryFirstOrDefault operation with the captured arguments.</summary>
    public TResult? FirstOrDefault(OrmSession session, in TArgs args)
        => Run(session, args, static s => s.Command.QueryFirstOrDefault(s.Arguments, s.Rows));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public TResult? FirstOrDefault(OrmSession session, in TArgs args, CompiledMapping<TResult> mapping)
        => Run(session, args, static s => s.Command.QueryFirstOrDefault(s.Arguments, s.Rows), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Admits synchronously and returns the original QueryFirstOrDefaultAsync completion.</summary>
    public Task<TResult?> FirstOrDefaultAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QueryFirstOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public Task<TResult?> FirstOrDefaultAsync(OrmSession session, TArgs args, CompiledMapping<TResult> mapping, CancellationToken cancellationToken)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QueryFirstOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Runs the original Dapper.AOT QuerySingle operation with the captured arguments.</summary>
    public TResult Single(OrmSession session, in TArgs args)
        => Run(session, args, static s => s.Command.QuerySingle(s.Arguments, s.Rows));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public TResult Single(OrmSession session, in TArgs args, CompiledMapping<TResult> mapping)
        => Run(session, args, static s => s.Command.QuerySingle(s.Arguments, s.Rows), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Admits synchronously and returns the original QuerySingleAsync completion.</summary>
    public Task<TResult> SingleAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QuerySingleAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public Task<TResult> SingleAsync(OrmSession session, TArgs args, CompiledMapping<TResult> mapping, CancellationToken cancellationToken)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QuerySingleAsync(s.Arguments, s.Rows, cancellationToken: token), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Runs the original Dapper.AOT QuerySingleOrDefault operation with the captured arguments.</summary>
    public TResult? SingleOrDefault(OrmSession session, in TArgs args)
        => Run(session, args, static s => s.Command.QuerySingleOrDefault(s.Arguments, s.Rows));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public TResult? SingleOrDefault(OrmSession session, in TArgs args, CompiledMapping<TResult> mapping)
        => Run(session, args, static s => s.Command.QuerySingleOrDefault(s.Arguments, s.Rows), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Admits synchronously and returns the original QuerySingleOrDefaultAsync completion.</summary>
    public Task<TResult?> SingleOrDefaultAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QuerySingleOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token));

    /// <summary>Executes the resolved cardinality with the caller-supplied mapping.</summary>
    public Task<TResult?> SingleOrDefaultAsync(OrmSession session, TArgs args, CompiledMapping<TResult> mapping, CancellationToken cancellationToken)
        => RunAsync(session, args, cancellationToken,
            static (s, token) => s.Command.QuerySingleOrDefaultAsync(s.Arguments, s.Rows, cancellationToken: token), ExecutionArgument.NotNull(mapping, "KORM-MAP-001"));

    /// <summary>Returns a single-use stream over frozen arguments with lazy admission.</summary>
    public IAsyncEnumerable<TResult> StreamAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
    {
        ExecutionArgument.NotNull(session);
        return new SingleUseStream<TResult>(token =>
        {
            var state = Prepare(session, args, token);
            try { return state.Command.QueryUnbufferedAsync(state.Arguments, state.Rows, token).GetAsyncEnumerator(token); }
            catch { session.Release(); throw; }
        }, session, cancellationToken);
    }

    /// <summary>Creates a fresh, single-use entry after validating the frozen arguments.</summary>
    public ExecutionCommand AsCommand(in TArgs args, CommandOptions? options = null) =>
        AsCommand(in args, options, null);

    /// <summary>Creates a single-use entry with the caller's explicit result mapping.</summary>
    public ExecutionCommand AsCommand(in TArgs args, CommandOptions? options, CompiledMapping<TResult>? mappingOverride)
    {
        validateArguments(args);
        return new ExecutionCommand(template.Sql, template.Profile, CommandType.Text, options ?? new(),
            new CompiledExecutionArguments<TArgs>(args, createFactory), ExecutionResultContract.Single(template.Result, mappingOverride ?? mapping));
    }
}
