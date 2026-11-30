using System.Data;

namespace Korda.Orm.Execution;

/// <summary>A single-use provider command with frozen arguments and an explicit result contract.</summary>
public sealed class ExecutionCommand
{
    private int state;
    internal ExecutionCommand(string sql, SqlProfile profile, CommandType commandType, CommandOptions options,
        IExecutionArguments arguments, ExecutionResultContract result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        Sql = sql;
        Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        CommandType = commandType;
        Options = options ?? throw new ArgumentNullException(nameof(options));
        Arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
        Result = result ?? throw new ArgumentNullException(nameof(result));
    }

    /// <summary>The SQL text or procedure name.</summary>
    public string Sql { get; }
    /// <summary>The complete required execution profile.</summary>
    public SqlProfile Profile { get; }
    /// <summary>The command's declared dispatch kind.</summary>
    public CommandType CommandType { get; }
    /// <summary>The immutable options captured by this command.</summary>
    public CommandOptions Options { get; }
    /// <summary>The declared single result shape, when present.</summary>
    public ResultShape? DeclaredResult => Result.Declared?.Shape;
    internal bool RequiresZeroRowsets { get; init; }
    internal StatementSessionRequirement SessionRequirement { get; init; }
    internal IExecutionArguments Arguments { get; }
    internal ExecutionResultContract Result { get; }
    internal bool TryClaim() => Interlocked.CompareExchange(ref state, 1, 0) == 0;
    internal void MarkCompleted() => Volatile.Write(ref state, 2);
    internal void MarkFailed() => Volatile.Write(ref state, 3);
}
