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
        Claim();
        using var scope = new RelationId.AllocationScope(start, count);
        var result = factory(state);
        if (scope.Used != count) throw new InvalidOperationException("The SQL replay did not use its reserved relation identities.");
        return result;
    }

    /// <summary>Replays reservations from before and after an observable input, preserving the gap between the two ranges.</summary>
    public TResult ReplayWithFollowing<TState, TResult>(CompiledRelationCapture following, TState state, Func<TState, TResult> factory)
    {
        ArgumentNullException.ThrowIfNull(following);
        ArgumentNullException.ThrowIfNull(factory);
        if (ReferenceEquals(this, following)) throw new ArgumentException("The following reservation must be distinct.", nameof(following));
        Claim();
        following.Claim();
        using var scope = new RelationId.AllocationScope(start, count, following.start, following.count);
        var result = factory(state);
        if (scope.Used != checked(count + following.count))
            throw new InvalidOperationException("The SQL replay did not use its reserved relation identities.");
        return result;
    }

    private void Claim()
    {
        if (Interlocked.Exchange(ref claimed, 1) != 0)
            throw new InvalidOperationException("A compiled SQL expression can be replayed only once.");
    }
}
