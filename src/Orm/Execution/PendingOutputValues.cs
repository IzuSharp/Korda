namespace Korda.Orm.Execution;

internal sealed class PendingOutputValues
{
    private interface IStagedValue { void Publish(); }
    private sealed class StagedValue<T>(OutputValue<T> slot, T value) : IStagedValue
    {
        public void Publish() => slot.Publish(value);
    }

    private readonly List<IOutputSlot> claimed = [];
    private readonly List<IStagedValue> staged = [];

    internal void AddClaim(IOutputSlot slot) => claimed.Add(slot);
    internal void Stage<T>(OutputValue<T> slot, T value) => staged.Add(new StagedValue<T>(slot, value));

    internal void Publish()
    {
        foreach (var entry in staged) entry.Publish();
        staged.Clear();
        claimed.Clear();
    }

    internal void Discard()
    {
        staged.Clear();
        foreach (var slot in claimed) slot.FailClaimed();
        claimed.Clear();
    }
}
