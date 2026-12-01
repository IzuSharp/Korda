using System.ComponentModel;

namespace Korda.Orm.Execution;

/// <summary>Preserves relation identities allocated by a structural SQL expression at its original argument position.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public class CompiledRelationCapture
{
    private readonly int count;
    private readonly long start;
    private int claimed;

    /// <summary>Reserves the disjoint identities before evaluating later source arguments.</summary>
    public CompiledRelationCapture(int relationCount)
    {
        start = RelationId.Reserve(relationCount);
        count = relationCount;
    }

    /// <summary>Replays a structural expression once using its retained state and reserved identities.</summary>
    public TResult Replay<TState, TResult>(TState state, Func<TState, TResult> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (Interlocked.Exchange(ref claimed, 1) != 0)
            throw new InvalidOperationException("A compiled SQL expression can be replayed only once.");
        using var scope = new RelationId.AllocationScope(start, count);
        var result = factory(state);
        if (scope.Used != count) throw new InvalidOperationException("The SQL replay did not use its reserved relation identities.");
        return result;
    }
}
