namespace Korda.Orm.Execution;

internal interface IOutputSlot
{
    bool IsFresh { get; }
    bool TryClaim();
    void FailClaimed();
}

/// <summary>A single-use, typed output that becomes available after successful command cleanup.</summary>
public sealed class OutputValue<T> : IOutputSlot
{
    private const int Fresh = 0, Claimed = 1, Published = 2, Failed = 3;
    private int state;
    private T value = default!;

    /// <summary>Whether execution has published a decoded value.</summary>
    public bool IsAvailable => Volatile.Read(ref state) == Published;
    /// <summary>The decoded output of a completed invocation.</summary>
    public T Value => IsAvailable ? value : throw new KordaOrmException(
        "KORM-EXEC-OUTPUT", "Output", "The output value is not available.");

    /// <summary>Retrieves a published value without throwing.</summary>
    public bool TryGetValue(out T value)
    {
        bool available = IsAvailable;
        value = available ? this.value : default!;
        return available;
    }

    bool IOutputSlot.IsFresh => Volatile.Read(ref state) == Fresh;
    bool IOutputSlot.TryClaim() => Interlocked.CompareExchange(ref state, Claimed, Fresh) == Fresh;
    void IOutputSlot.FailClaimed() => Interlocked.CompareExchange(ref state, Failed, Claimed);

    internal void Publish(T result)
    {
        value = result;
        Volatile.Write(ref state, Published);
    }
}
