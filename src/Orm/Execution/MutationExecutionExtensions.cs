using System.Data;
using Dapper;

namespace Korda.Orm.Execution;

/// <summary>Runs nonquery commands using the original Dapper.AOT nonquery methods.</summary>
public static class MutationExecutionExtensions
{
    /// <summary>Renders and executes the statement and returns the provider's affected count.</summary>
    public static int Execute(this Mutation mutation, OrmSession session)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        return SqlRenderer.RenderAndBind(mutation, session.Profile).Execute(session);
    }

    /// <summary>Checks cancellation before rendering, then executes the statement asynchronously.</summary>
    public static Task<int> ExecuteAsync(this Mutation mutation, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(cancellationToken);
        return SqlRenderer.RenderAndBind(mutation, session.Profile).ExecuteAsync(session, cancellationToken);
    }

    /// <summary>Renders and executes the statement and returns the provider's affected count.</summary>
    public static int Execute(this DdlCommand command, OrmSession session)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        return SqlRenderer.RenderAndBind(command, session.Profile).Execute(session);
    }

    /// <summary>Checks cancellation before rendering, then executes the statement asynchronously.</summary>
    public static Task<int> ExecuteAsync(this DdlCommand command, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(cancellationToken);
        return SqlRenderer.RenderAndBind(command, session.Profile).ExecuteAsync(session, cancellationToken);
    }

    /// <summary>Renders and executes the statement and returns the provider's affected count.</summary>
    public static int Execute(this SqlStatement statement, OrmSession session)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        return SqlRenderer.RenderAndBind(statement, session.Profile).Execute(session);
    }

    /// <summary>Checks cancellation before rendering, then executes the statement asynchronously.</summary>
    public static Task<int> ExecuteAsync(this SqlStatement statement, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(cancellationToken);
        return SqlRenderer.RenderAndBind(statement, session.Profile).ExecuteAsync(session, cancellationToken);
    }

    /// <summary>Renders and executes the statement and returns the provider's affected count.</summary>
    public static int Execute(this DeclaredSqlCommand command, OrmSession session)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(default);
        return SqlRenderer.RenderAndBind(command, session.Profile).Execute(session);
    }

    /// <summary>Checks cancellation before rendering, then executes the statement asynchronously.</summary>
    public static Task<int> ExecuteAsync(this DeclaredSqlCommand command, OrmSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(cancellationToken);
        return SqlRenderer.RenderAndBind(command, session.Profile).ExecuteAsync(session, cancellationToken);
    }

    /// <summary>Executes a bound nonquery once and returns the driver's affected count.</summary>
    public static int Execute(this BoundMutation command, OrmSession session)
    {
        var state = Prepare(command, session, default);
        try { return NonQueryExecution.Execute(state.Command, state.Arguments, command.Template.RequiresZeroRowsets); }
        finally { session.Release(); }
    }

    /// <summary>Admits a bound nonquery once and returns its asynchronous completion.</summary>
    public static Task<int> ExecuteAsync(this BoundMutation command, OrmSession session, CancellationToken cancellationToken = default)
    {
        var state = Prepare(command, session, cancellationToken);
        return Completion.Await(session, (state, command.Template.RequiresZeroRowsets), cancellationToken,
            static (s, token) => NonQueryExecution.ExecuteAsync(s.state.Command, s.state.Arguments, s.RequiresZeroRowsets, token));
    }

    private static (Command<BoundArguments> Command, BoundArguments Arguments) Prepare(BoundMutation command,
        OrmSession session, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        var template = command.Template;
        session.ValidateProfile(template.Profile);
        session.CheckRequirement(template.SessionRequirement);
        var args = new BoundArguments(template.Id, template.Parameters, command.Values);
        BoundPreflight.Validate(args, session);
        var original = DapperAotExtensions.Command(session.Connection, session.Transaction, template.Sql, CommandType.Text,
            session.Options.TimeoutSeconds ?? -1, session.Services.Commands);
        session.Enter();
        if (command.TryConsume()) return (original, args);
        session.Release();
        throw OrmSession.Consumed();
    }
}

internal static class NonQueryExecution
{
    // A declared DML fragment promises zero rowsets. ExecuteNonQuery hides a RETURNING rowset,
    // so use the original runtime's command-owning reader for that distinct contract.
    internal static int Execute<TArgs>(Command<TArgs> command, TArgs args, bool requiresZeroRowsets)
    {
        if (!requiresZeroRowsets) return command.Execute(args);
        using var reader = command.ExecuteReader(args);
        do { CheckWidth(reader.FieldCount); } while (reader.NextResult());
        return reader.RecordsAffected;
    }

    internal static Task<int> ExecuteAsync<TArgs>(Command<TArgs> command, TArgs args,
        bool requiresZeroRowsets, CancellationToken token)
        => requiresZeroRowsets ? ReadStatuses(command, args, token) : command.ExecuteAsync(args, token);

    private static async Task<int> ReadStatuses<TArgs>(Command<TArgs> command, TArgs args, CancellationToken token)
    {
        await using var reader = await command.ExecuteReaderAsync(args, cancellationToken: token).ConfigureAwait(false);
        do { CheckWidth(reader.FieldCount); } while (await reader.NextResultAsync(token).ConfigureAwait(false));
        return reader.RecordsAffected;
    }

    private static void CheckWidth(int width)
    {
        if (width > 0) throw new KordaOrmException("KORM-GRID-EXTRA", "Execute",
            "A nonreturning SQL command produced a result set.");
    }
}
