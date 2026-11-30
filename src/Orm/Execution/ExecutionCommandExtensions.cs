using System.Data;

namespace Korda.Orm.Execution;

/// <summary>Transfers a bound invocation and executes a single command entry.</summary>
public static class ExecutionCommandExtensions
{
    /// <summary>Transfers single-use ownership of a validated nonquery invocation.</summary>
    public static ExecutionCommand AsCommand(this BoundMutation command, CommandOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var template = command.Template;
        var result = new ExecutionCommand(template.Sql, template.Profile, CommandType.Text, options ?? new(),
            new RuntimeExecutionArguments(new(template.Id, template.Parameters, command.Values)), ExecutionResultContract.NonQuery)
            { SessionRequirement = template.SessionRequirement, RequiresZeroRowsets = template.RequiresZeroRowsets };
        return command.TryConsume() ? result : throw OrmSession.Consumed();
    }

    /// <summary>Transfers a typed bound invocation and its optional explicit result mapping.</summary>
    public static ExecutionCommand AsCommand<T>(this BoundCommand<T> command, CommandOptions? options = null, CompiledMapping<T>? mapping = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var template = command.Template;
        var result = new ExecutionCommand(template.Sql, template.Profile, CommandType.Text, options ?? new(),
            new RuntimeExecutionArguments(new(template.Id, template.Parameters, command.Values)), ExecutionResultContract.Single(template.Result, mapping));
        return command.TryConsume() ? result : throw OrmSession.Consumed();
    }

    /// <summary>Executes the command once, releasing the lease before returning its affected count.</summary>
    public static int Execute(this ExecutionCommand command, OrmSession session)
    {
        var context = Admit(command, session, default);
        try
        {
            int result = command.Arguments.ExecuteOriginal(context);
            context.Outputs.Publish();
            command.MarkCompleted();
            return result;
        }
        catch { context.Outputs.Discard(); command.MarkFailed(); throw; }
        finally { session.Release(); }
    }

    /// <summary>Claims the command synchronously and returns the original asynchronous execution completion.</summary>
    public static Task<int> ExecuteAsync(this ExecutionCommand command, OrmSession session, CancellationToken cancellationToken = default)
    {
        var context = Admit(command, session, cancellationToken);
        return Completion.Await(session, (command, context), cancellationToken, static async (state, token) =>
        {
            try
            {
                int result = await state.command.Arguments.ExecuteOriginalAsync(state.context, token).ConfigureAwait(false);
                state.context.Outputs.Publish();
                state.command.MarkCompleted();
                return result;
            }
            catch { state.context.Outputs.Discard(); state.command.MarkFailed(); throw; }
        });
    }

    private static SingleExecutionContext Admit(ExecutionCommand command, OrmSession session, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Before(token);
        session.ValidateProfile(command.Profile);
        session.CheckRequirement(command.SessionRequirement);
        session.Services.ValidateConnection(session.Connection, session.Transaction);
        if (command.CommandType != CommandType.Text &&
            (command.CommandType != CommandType.StoredProcedure || !session.Services.GetExecutionCapabilities(session.Connection).StoredProcedures))
            throw OrmSession.Incompatible();
        command.Arguments.Preflight(session.Services, command.CommandType);
        command.Result.Declared?.Preflight(session.Services);
        var slots = command.Arguments.OutputSlots;
        if (slots.Length > 0 && slots.Distinct(ReferenceEqualityComparer.Instance).Count() != slots.Length)
            throw new KordaOrmException("KORM-EXEC-OUTPUT", "Preflight", "An output slot occurs more than once.");
        var pending = new PendingOutputValues();
        var context = new SingleExecutionContext(session.Connection, session.Transaction, command.Sql, command.CommandType,
            command.Options.TimeoutSeconds ?? session.Options.TimeoutSeconds ?? -1, session.Services, pending, command.RequiresZeroRowsets);
        session.Enter();
        if (!command.TryClaim())
        {
            session.Release();
            throw OrmSession.Consumed();
        }
        try
        {
            foreach (var slot in slots)
            {
                if (!slot.TryClaim()) throw new KordaOrmException("KORM-EXEC-OUTPUT", "Claim", "The output slot has already been claimed.");
                pending.AddClaim(slot);
            }
            return context;
        }
        catch { pending.Discard(); command.MarkFailed(); session.Release(); throw; }
    }
}
