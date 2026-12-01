using System.Data;
using Dapper;

namespace Korda.Orm.Execution;

/// <summary>An immutable compiled nonquery command with statically validated frozen arguments.</summary>
public sealed class CompiledCommand<TArgs> where TArgs : struct
{
    private readonly RenderedMutationTemplate template;
    private bool AllocatesKeyedSource { get; init; }
    private readonly CompiledArgumentValidator<TArgs> validateArguments;
    private readonly Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory;

    /// <summary>Stores the SQL and preparation policy shared by future independent invocations.</summary>
    public CompiledCommand(RenderedMutationTemplate template, CompiledArgumentValidator<TArgs> validateArguments,
        Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory)
    {
        this.template = ExecutionArgument.NotNull(template);
        this.validateArguments = ExecutionArgument.NotNull(validateArguments);
        this.createFactory = ExecutionArgument.NotNull(createFactory);
    }

    /// <summary>Creates a compiled keyed MERGE which allocates its derived relation at the ordinary render boundary.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static CompiledCommand<TArgs> ForKeyedQuery(RenderedMutationTemplate template, CompiledArgumentValidator<TArgs> validateArguments,
        Func<ProviderServices, CompiledArgumentFactory<TArgs>> createFactory) =>
        new(template, validateArguments, createFactory) { AllocatesKeyedSource = true };

    private Command<TArgs> Prepare(OrmSession session, in TArgs args, CancellationToken token)
    {
        ExecutionArgument.NotNull(session);
        session.Before(token);
        if (AllocatesKeyedSource) RelationId.Allocate();
        session.ValidateProfile(template.Profile);
        session.CheckRequirement(template.SessionRequirement);
        validateArguments(args);
        var factory = session.Prepare(this, createFactory);
        factory.Validate(args);
        session.Services.ValidateConnection(session.Connection, session.Transaction);
        var command = DapperAotExtensions.Command(session.Connection, session.Transaction, template.Sql, CommandType.Text,
            session.Options.TimeoutSeconds ?? -1, DeclaredNonQueryFactory<TArgs>.For(factory, template.RequiresZeroRowsets));
        session.Enter();
        return command;
    }

    /// <summary>Returns the original provider affected count or sentinel.</summary>
    public int Execute(OrmSession session, in TArgs args)
    {
        var command = Prepare(session, args, default);
        try { return command.Execute(args); }
        finally { session.Release(); }
    }

    /// <summary>Validates and admits synchronously, then executes the frozen invocation asynchronously.</summary>
    public Task<int> ExecuteAsync(OrmSession session, TArgs args, CancellationToken cancellationToken = default)
    {
        var command = Prepare(session, args, cancellationToken);
        return Completion.Await(session, (command, args), cancellationToken,
            static (state, token) => state.command.ExecuteAsync(state.args, token));
    }

    /// <summary>Creates a fresh, single-use entry after validating the frozen arguments.</summary>
    public ExecutionCommand AsCommand(in TArgs args, CommandOptions? options = null)
    {
        validateArguments(args);
        return new ExecutionCommand(template.Sql, template.Profile, CommandType.Text, options ?? new(),
            new CompiledExecutionArguments<TArgs>(args, createFactory), ExecutionResultContract.NonQuery)
            { SessionRequirement = template.SessionRequirement, RequiresZeroRowsets = template.RequiresZeroRowsets };
    }
}
