namespace Korda.Orm;

/// <summary>An optional joined row with presence independent of its projected values.</summary>
public readonly struct NestedRow<T>
{
    private readonly T value;

    private NestedRow(T value) => (this.value, HasValue) = (value, true);

    /// <summary>Whether the presence discriminator identified a child.</summary>
    public bool HasValue { get; }

    /// <summary>The projected child. Accessing an absent row throws.</summary>
    public T Value => HasValue ? value : throw new InvalidOperationException("The nested row is absent.");

    /// <summary>A join with no matching child.</summary>
    public static NestedRow<T> None => default;

    /// <summary>A matching row, including one whose projected values are all null.</summary>
    public static NestedRow<T> Some(T value) => new(value);
}
