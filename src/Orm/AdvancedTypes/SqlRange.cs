namespace Korda.Orm;

/// <summary>An inclusive or exclusive finite SQL range endpoint, or an unbounded endpoint.</summary>
public readonly struct RangeBound<T>
{
    private readonly byte kind;
    private readonly T value;

    private RangeBound(byte kind, T value) => (this.kind, this.value) = (kind, value);

    /// <summary>A missing endpoint. An infinite endpoint is always exclusive.</summary>
    public static RangeBound<T> Infinite => new(1, default!);

    /// <summary>Creates a finite endpoint with the declared inclusion policy.</summary>
    public static RangeBound<T> Finite(T value, bool inclusive)
    {
        SqlRange<T>.RequireCarrier();
        return new(inclusive ? (byte)3 : (byte)2, value);
    }

    /// <summary>Whether the endpoint is unbounded.</summary>
    public bool IsInfinite => kind != 0 ? kind == 1 : throw AdvancedTypeValidator.Invalid("range", "bound");

    /// <summary>Whether the range contains this finite endpoint.</summary>
    public bool IsInclusive => kind != 0 ? kind == 3 : throw AdvancedTypeValidator.Invalid("range", "bound");

    /// <summary>The endpoint value. Requires a finite bound.</summary>
    public T Value => kind >= 2 ? value : throw AdvancedTypeValidator.Invalid("range", "bound");
}

/// <summary>A neutral SQL integer range preserving its original finite and unbounded endpoints.</summary>
public readonly struct SqlRange<T>
{
    private readonly byte kind;
    private readonly RangeBound<T> lower;
    private readonly RangeBound<T> upper;

    private SqlRange(byte kind, RangeBound<T> lower, RangeBound<T> upper) =>
        (this.kind, this.lower, this.upper) = (kind, lower, upper);

    /// <summary>The explicitly empty SQL range.</summary>
    public static SqlRange<T> Empty
    {
        get { RequireCarrier(); return new(1, default, default); }
    }

    /// <summary>Whether the range is explicitly empty.</summary>
    public bool IsEmpty => kind != 0 ? kind == 1 : throw AdvancedTypeValidator.Invalid("range", "value");

    /// <summary>The lower endpoint of a nonempty range.</summary>
    public RangeBound<T> Lower => kind == 2 ? lower : throw AdvancedTypeValidator.Invalid("range", "lower");

    /// <summary>The upper endpoint of a nonempty range.</summary>
    public RangeBound<T> Upper => kind == 2 ? upper : throw AdvancedTypeValidator.Invalid("range", "upper");

    /// <summary>Constructs an interval in the built-in integer order without server canonicalization.</summary>
    public static SqlRange<T> Create(RangeBound<T> lower, RangeBound<T> upper, IComparer<T> comparer)
    {
        RequireCarrier();
        if (!ReferenceEquals(comparer, Comparer<T>.Default))
            throw AdvancedTypeValidator.Outside("range.comparer");
        bool lowerInfinite = lower.IsInfinite, upperInfinite = upper.IsInfinite;
        if (!lowerInfinite && !upperInfinite)
        {
            int order = comparer.Compare(lower.Value, upper.Value);
            if (order > 0) throw AdvancedTypeValidator.Invalid("range", "endpoints");
            if (order == 0 && !(lower.IsInclusive && upper.IsInclusive)) return Empty;
        }
        return new(2, lower, upper);
    }

    internal static void RequireCarrier()
    {
        if (typeof(T) != typeof(int) && typeof(T) != typeof(long))
            throw AdvancedTypeValidator.Outside("range.element");
    }
}
