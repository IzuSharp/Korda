namespace Korda.Orm;

/// <summary>Immutable structural limits for a nested collection and its encoded payload.</summary>
public sealed class NestedOptions
{
    internal NestedBudget Budget { get; }

    /// <summary>Creates a collection budget in bytes, items per collection and JSON container depth.</summary>
    public NestedOptions(int maxBytes = 1_048_576, int maxItems = 10_000, int maxDepth = 32)
        => Budget = new(maxBytes, maxItems, maxDepth);

    /// <summary>The maximum UTF-8 size of the complete collection field.</summary>
    public int MaxBytes => Budget.MaxBytes;
    /// <summary>The maximum number of row elements in each collection.</summary>
    public int MaxItems => Budget.MaxItems;
    /// <summary>The maximum nesting depth of this payload.</summary>
    public int MaxDepth => Budget.MaxDepth;
}
