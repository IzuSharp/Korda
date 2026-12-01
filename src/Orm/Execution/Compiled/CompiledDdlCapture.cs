using System.ComponentModel;

namespace Korda.Orm.Execution;

/// <summary>Retains the relation identities of one closed DDL expression for a possible profile miss.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class CompiledDdlCapture
{
    private readonly int count;
    private readonly long start;
    private Func<DdlCommand>? replay;

    /// <summary>Reserves the identities at the source command argument without building its SQL nodes.</summary>
    public CompiledDdlCapture(int relationCount, Func<DdlCommand> replay)
    {
        ArgumentNullException.ThrowIfNull(replay);
        start = RelationId.Reserve(relationCount);
        count = relationCount;
        this.replay = replay;
    }

    /// <summary>Reconstructs the command once with the same relation identities that its source evaluation reserved.</summary>
    public DdlCommand Replay()
    {
        var factory = Interlocked.Exchange(ref replay, null)
            ?? throw new InvalidOperationException("A compiled DDL capture can be replayed only once.");
        using var scope = new RelationId.AllocationScope(start, count);
        var command = factory();
        if (scope.Used != count) throw new InvalidOperationException("The DDL replay did not use its reserved relation identities.");
        return command;
    }
}
