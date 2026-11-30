namespace Korda.Orm;

/// <summary>The declared first endpoint of a SQL BETWEEN window frame.</summary>
public sealed class WindowFrameStart
{
    private readonly WindowSpec window;
    private readonly WindowFrameUnit unit;
    private readonly WindowBound start;

    internal WindowFrameStart(WindowSpec window, WindowFrameUnit unit, WindowBound start)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(start);
        (this.window, this.unit, this.start) = (window, unit, start);
    }

    /// <summary>Closes the frame with the ordered upper endpoint.</summary>
    public WindowSpec And(WindowBound end) => unit switch
    {
        WindowFrameUnit.Rows => window.RowsBetween(start, end),
        WindowFrameUnit.Range => window.RangeBetween(start, end),
        WindowFrameUnit.Groups => window.GroupsBetween(start, end),
        _ => throw SqlSemanticBuilder.InvalidWindow("Unknown frame unit.")
    };
}

public static partial class ExtendedRelationalOperations
{
    /// <summary>Starts a physical row frame and preserves the lower endpoint until AND supplies the upper endpoint.</summary>
    public static WindowFrameStart RowsBetween(this WindowSpec window, WindowBound start) => new(window, WindowFrameUnit.Rows, start);
    /// <summary>Starts a range frame over order key values.</summary>
    public static WindowFrameStart RangeBetween(this WindowSpec window, WindowBound start) => new(window, WindowFrameUnit.Range, start);
    /// <summary>Starts a peer group frame.</summary>
    public static WindowFrameStart GroupsBetween(this WindowSpec window, WindowBound start) => new(window, WindowFrameUnit.Groups, start);

    /// <summary>Uses the shorthand ROWS frame whose upper endpoint defaults to CURRENT ROW.</summary>
    public static WindowSpec Rows(this WindowSpec window, WindowBound start) => window.RowsBetween(start, WindowBound.CurrentRow);
    /// <summary>Uses the shorthand RANGE frame whose upper endpoint defaults to CURRENT ROW.</summary>
    public static WindowSpec Range(this WindowSpec window, WindowBound start) => window.RangeBetween(start, WindowBound.CurrentRow);
    /// <summary>Uses the shorthand GROUPS frame whose upper endpoint defaults to CURRENT ROW.</summary>
    public static WindowSpec Groups(this WindowSpec window, WindowBound start) => window.GroupsBetween(start, WindowBound.CurrentRow);
}
