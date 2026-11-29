// Independent SQL semantics informed by jOOQ 3.21.10 (Apache-2.0),
// WindowSpecificationImpl.accept and AbstractWindowFunction at 3c58109e7ab69772de75e640852935ee7e284177.
using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Starts an empty window specification.</summary>
    public static WindowSpec Window() => new(SqlSemanticBuilder.Window([], [], null, null), ParameterValues.Empty);

    /// <summary>Refines a named window declared by the enclosing query.</summary>
    public static WindowSpec Window(NamedWindow parent) =>
        new(SqlSemanticBuilder.Window([], [], null, parent.Node.Name), parent.Captured, parent);

    /// <summary>Creates the row-number function for use with OVER.</summary>
    public static Field<long> RowNumber() => Ranking(FunctionId.RowNumber);

    /// <summary>Creates the rank function, leaving gaps after tied rows.</summary>
    public static Field<long> Rank() => Ranking(FunctionId.Rank);

    /// <summary>Creates the rank function with consecutive ranks for distinct peer groups.</summary>
    public static Field<long> DenseRank() => Ranking(FunctionId.DenseRank);

    private static Field<long> Ranking(FunctionId id) => new(SqlTypes.Int64,
        SqlSemanticBuilder.Function(id, [], SqlTypes.Int64.Descriptor, null, false), ParameterValues.Empty);
}

public static partial class RelationalOperations
{
    /// <summary>Replaces the partition keys of this window.</summary>
    public static WindowSpec PartitionBy(this WindowSpec window, params IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var partition = ImmutableArray.CreateBuilder<SqlNode>(fields.Length);
        var captured = window.Captured;
        foreach (var field in fields)
        {
            var payload = QueryProjection.Payload(field);
            if (payload.Node is LiteralNode { IsOmittedField: true }) continue;
            partition.Add(payload.Node);
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        return WindowSpecificationModel.Changed(window, window.Node with { Partition = partition.ToImmutable() }, captured);
    }

    /// <summary>Replaces the order keys of this window.</summary>
    public static WindowSpec OrderBy(this WindowSpec window, params SortField[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        fields = PreferenceSort.Present(fields);
        var order = ImmutableArray.CreateBuilder<SortNode>(fields.Length);
        var captured = window.Captured;
        foreach (var sort in fields)
        {
            ArgumentNullException.ThrowIfNull(sort);
            if (!Enum.IsDefined(sort.Direction) || !Enum.IsDefined(sort.Nulls))
                throw Diagnostics.Argument("KORM-QUERY-004", nameof(fields), "Unknown window sort policy.");
            var payload = QueryProjection.Payload(sort.Field);
            order.Add(new(payload.Node, sort.Direction, sort.Nulls));
            captured = ParameterValues.MergeCaptured(captured, payload.Captured);
        }
        var node = window.Node with { Order = order.MoveToImmutable() };
        SqlSemanticBuilder.ValidateFrame(node);
        return WindowSpecificationModel.Changed(window, node, captured);
    }

    /// <summary>Uses a physical row count for both inclusive frame bounds.</summary>
    public static WindowSpec RowsBetween(this WindowSpec window, WindowBound start, WindowBound end) =>
        Frame(window, WindowFrameUnit.Rows, start, end);

    /// <summary>Uses order-key values for both inclusive frame bounds.</summary>
    public static WindowSpec RangeBetween(this WindowSpec window, WindowBound start, WindowBound end) =>
        Frame(window, WindowFrameUnit.Range, start, end);

    /// <summary>Uses peer groups for both inclusive frame bounds.</summary>
    public static WindowSpec GroupsBetween(this WindowSpec window, WindowBound start, WindowBound end) =>
        Frame(window, WindowFrameUnit.Groups, start, end);

    private static WindowSpec Frame(WindowSpec window, WindowFrameUnit unit, WindowBound start, WindowBound end)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);
        var node = window.Node with { Frame = new(unit, start, end, null) };
        SqlSemanticBuilder.ValidateFrame(node);
        var captured = ParameterValues.MergeCaptured(window.Captured, start.Captured);
        return WindowSpecificationModel.Changed(window, node, ParameterValues.MergeCaptured(captured, end.Captured));
    }

    /// <summary>Replaces the exclusion of an existing frame. Explicit NO OTHERS remains observable.</summary>
    public static WindowSpec Exclude(this WindowSpec window, WindowExclusion exclusion)
    {
        if (window.Node.Frame is not { } frame || !Enum.IsDefined(exclusion))
            throw SqlSemanticBuilder.InvalidWindow("Exclusion requires an existing frame and a known policy.");
        return WindowSpecificationModel.Changed(window, window.Node with { Frame = frame with { Exclusion = exclusion } }, window.Captured);
    }

    /// <summary>Declares a query-local name for this specification.</summary>
    public static NamedWindow As(this WindowSpec window, string name) =>
        new(new(SqlName.Segment(name), window.Node), window.Captured, window);

    /// <summary>Adds a named window definition to this SELECT.</summary>
    public static Query<T> Window<T>(this Query<T> query, NamedWindow window)
    {
        if (query.Node is not SelectNode select)
            throw new KordaOrmException("KORM-QUERY-001", "Window", "A named WINDOW clause belongs to a SELECT.");
        if (select.Windows.Any(existing => existing.Name == window.Node.Name))
            throw new KordaOrmException("KORM-SCOPE-002", "Window", "A window with that name is already declared.");
        return new(query.Projection, select with { Windows = select.Windows.Add(window.Node) },
            ParameterValues.MergeCaptured(query.Captured, window.Captured));
    }

    /// <summary>Evaluates this aggregate or window function over an inline specification.</summary>
    public static Field<T> Over<T>(this Field<T> function, WindowSpec window) =>
        ApplyWindow(function, window.Node, null, window.Captured);

    /// <summary>Evaluates this aggregate or window function over a query-local named window.</summary>
    public static Field<T> Over<T>(this Field<T> function, NamedWindow window) =>
        ApplyWindow(function, window.Node.Definition, window.Node.Name, window.Captured);

    private static Field<T> ApplyWindow<T>(Field<T> function, WindowNode definition, string? name, ParameterValues captured)
    {
        SqlNode node = SqlSemanticBuilder.ApplyWindow(function.Node, definition, name, function.TypeDescriptor);
        if (name is not null)
        {
            var binding = new NamedWindowNode(name, definition);
            node = node switch { OverNode over => over with { DeclaredWindow = binding },
                WindowCallNode call => call with { DeclaredWindow = binding }, _ => node };
        }
        return new(function.Type, node, ParameterValues.MergeCaptured(function.Captured, captured));
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static KordaOrmException InvalidWindow(string message) => new("KORM-QUERY-004", "Window", message);

    internal static SqlNode ApplyWindow(SqlNode function, WindowNode definition, string? name, SqlTypeDescriptor result)
    {
        if (function is WindowCallNode pending)
        {
            if (pending.WindowName is not null || pending.InlineWindow is not null)
                throw InvalidWindow("This function already has an OVER clause.");
            ValidateWindowApplication(pending.Function, definition);
            return pending with { WindowName = name, InlineWindow = name is null ? definition : null };
        }
        ValidateWindowApplication(function, definition);
        return Over(function, name is null ? definition : null, name, result, EffectiveConversion(function));
    }

    internal static bool RequiresWindow(SqlNode function) => function is NamedFunctionNode { Category: FunctionCategory.Window } ||
        function is FunctionNode { Function: FunctionId.RowNumber or FunctionId.Rank or FunctionId.DenseRank or
            FunctionId.PercentRank or FunctionId.CumeDist or FunctionId.Ntile or FunctionId.Lag or FunctionId.Lead or
            FunctionId.FirstValue or FunctionId.LastValue or FunctionId.NthValue or FunctionId.RatioToReport };

    internal static void ValidateWindowApplication(SqlNode function, WindowNode window)
    {
        if (function is FunctionNode { Function: FunctionId.RowNumber or FunctionId.Rank or FunctionId.DenseRank or
            FunctionId.PercentRank or FunctionId.CumeDist or FunctionId.Ntile or FunctionId.Lag or FunctionId.Lead } &&
            window.Frame is not null)
            throw InvalidWindow("This window function cannot accept an explicit frame.");
        if (!RequiresWindow(function) && !QueryExpressions.IsAggregate(function))
            throw InvalidWindow("OVER requires a window or aggregate function.");
    }

    internal static void ValidateFrame(WindowNode window)
    {
        if (window.Frame is not { } frame) return;
        if (frame.Start.Kind == WindowBoundKind.UnboundedFollowing || frame.End.Kind == WindowBoundKind.UnboundedPreceding ||
            frame.Start.Kind > frame.End.Kind)
            throw InvalidWindow("The frame bounds are in an invalid category order.");
        // Inherited order becomes visible when the enclosing SELECT has declared all windows.
        if (window.BaseWindowName is not null && window.Order.IsEmpty) return;
        if (frame.Unit == WindowFrameUnit.Groups && window.Order.IsEmpty)
            throw InvalidWindow("A GROUPS frame requires an order key.");
        bool hasOffset = frame.Start.Kind is WindowBoundKind.Preceding or WindowBoundKind.Following ||
            frame.End.Kind is WindowBoundKind.Preceding or WindowBoundKind.Following;
        if (frame.Unit == WindowFrameUnit.Range && hasOffset &&
            (window.Order.Length != 1 || !IsNumericOrder(window.Order[0].Expression)))
            throw InvalidWindow("RANGE with an offset requires exactly one numeric order key.");
    }
}
