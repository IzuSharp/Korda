using System.ComponentModel;

namespace Korda.Orm.Execution;

/// <summary>Retains the relation identities of a closed DDL or control statement for a possible profile miss.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class CompiledDdlCapture
{
    private readonly int count;
    private readonly long start;
    private readonly Func<DdlCommand>? replay;
    private int claimed;

    /// <summary>Reserves the identities at the source command argument without building its SQL nodes.</summary>
    public CompiledDdlCapture(int relationCount, Func<DdlCommand> replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        start = RelationId.Reserve(relationCount);
        count = relationCount;
        this.replay = replay;
    }

    /// <summary>Reserves identities for a generated replay with explicitly typed state.</summary>
    public CompiledDdlCapture(int relationCount)
    {
        start = RelationId.Reserve(relationCount);
        count = relationCount;
    }

    /// <summary>Reconstructs the command once with the same relation identities that its source evaluation reserved.</summary>
    public DdlCommand Replay()
    {
        if (replay is null) throw new InvalidOperationException("This DDL capture requires its retained source state.");
        return Replay(replay, static factory => factory());
    }

    /// <summary>Reconstructs the command with the original retained declarations and reserved identities.</summary>
    public DdlCommand Replay<TState>(TState state, Func<TState, DdlCommand> factory) => ReplayCore(state, factory);

    /// <summary>Reconstructs a static control statement with its retained declarations and original relation identities.</summary>
    public SqlStatement ReplayStatement<TState>(TState state, Func<TState, SqlStatement> factory) => ReplayCore(state, factory);

    private TPart ReplayCore<TState, TPart>(TState state, Func<TState, TPart> factory) where TPart : IStatementPart
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (Interlocked.Exchange(ref claimed, 1) != 0)
            throw new InvalidOperationException("A compiled DDL capture can be replayed only once.");
        using var scope = new RelationId.AllocationScope(start, count);
        var command = factory(state);
        if (scope.Used != count) throw new InvalidOperationException("The DDL replay did not use its reserved relation identities.");
        return command;
    }
}
