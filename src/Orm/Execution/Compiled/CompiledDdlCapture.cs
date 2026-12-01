using System.ComponentModel;

namespace Korda.Orm.Execution;

/// <summary>Retains the relation identities of a closed DDL or control statement for a possible profile miss.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class CompiledDdlCapture : CompiledRelationCapture
{
    private readonly Func<DdlCommand>? replay;

    /// <summary>Reserves the identities at the source command argument without building its SQL nodes.</summary>
    public CompiledDdlCapture(int relationCount, Func<DdlCommand> replay) : base(CheckFactory(relationCount, replay)) =>
        this.replay = replay;

    private static int CheckFactory(int count, Func<DdlCommand> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        return count;
    }

    /// <summary>Reserves identities for a generated replay with explicitly typed state.</summary>
    public CompiledDdlCapture(int relationCount) : base(relationCount) { }

    /// <summary>Reconstructs the command once with the same relation identities that its source evaluation reserved.</summary>
    public DdlCommand Replay()
    {
        if (replay is null) throw new InvalidOperationException("This DDL capture requires its retained source state.");
        return Replay(replay, static factory => factory());
    }

    /// <summary>Reconstructs the command with the original retained declarations and reserved identities.</summary>
    public DdlCommand Replay<TState>(TState state, Func<TState, DdlCommand> factory) =>
        base.Replay<TState, DdlCommand>(state, factory);

    /// <summary>Reconstructs a static control statement with its retained declarations and original relation identities.</summary>
    public SqlStatement ReplayStatement<TState>(TState state, Func<TState, SqlStatement> factory) =>
        base.Replay<TState, SqlStatement>(state, factory);
}
