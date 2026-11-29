// Source: jOOQ 3.21.10 WindowSpecificationImpl, WindowDefinitionImpl and SelectImpl.$window.
using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Reads and replaces the declared operands of SELECT windows and their frames.</summary>
public static class WindowSpecificationModel
{
    /// <summary>Reads each WINDOW declaration in source order.</summary>
    public static ImmutableArray<NamedWindow> GetWindows<T>(this Query<T> query)
    {
        var block = QueryOperations.RequireSelect(query.Node, "Window");
        var resolver = new WindowResolver(block.Windows);
        var definitions = new Dictionary<string, NamedWindow>(StringComparer.Ordinal);
        foreach (var item in resolver.Ordered)
        {
            var parent = item.Definition.BaseWindowName is { } name ? definitions[name] : null;
            var captures = ModelCaptures.From(query.Captured, [item.Definition]);
            if (parent is not null) captures = ParameterValues.MergeCaptured(captures, parent.Captured);
            var spec = new WindowSpec(item.Definition, captures, parent);
            definitions.Add(item.Name, new(item, captures, spec));
        }
        return [.. block.Windows.Select(w => definitions[w.Name])];
    }

    /// <summary>Replaces all WINDOW declarations, retaining only their live captures.</summary>
    public static Query<T> WithWindows<T>(this Query<T> query, IEnumerable<NamedWindow> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var block = QueryOperations.RequireSelect(query.Node, "Window");
        var kept = block with { Windows = [] };
        var captures = ModelCaptures.From(query.Captured, [kept]);
        var items = ImmutableArray.CreateBuilder<NamedWindowNode>();
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            items.Add(definition.Node);
            captures = ParameterValues.MergeCaptured(captures, definition.Captured);
        }
        var selected = kept with { Windows = items.ToImmutable() };
        _ = new WindowResolver(selected.Windows);
        return new(query.Projection, selected, captures);
    }

    /// <summary>Reads the unqualified name declared by a named window.</summary>
    public static SqlName GetName(this NamedWindow window) => new([window.Node.Name]);

    /// <summary>Reads the original specification used to declare the window.</summary>
    public static WindowSpec GetSpecification(this NamedWindow window) => window.Specification;

    /// <summary>Reads the original parent of an inherited specification.</summary>
    public static NamedWindow? GetWindowDefinition(this WindowSpec spec) => spec.DeclaredParent;

    /// <summary>Reads the partition expressions in declaration order.</summary>
    public static ImmutableArray<SqlFieldOperand> GetPartitionBy(this WindowSpec spec) =>
        [.. spec.Node.Partition.Select(node => new SqlFieldOperand(node, spec.Captured))];

    /// <summary>Reads the sort expressions with their exact direction and NULL policy.</summary>
    public static ImmutableArray<SqlSortOperand> GetOrderBy(this WindowSpec spec) =>
        [.. spec.Node.Order.Select(sort => new SqlSortOperand(sort, spec.Captured))];

    /// <summary>Reads the unit of an explicit frame.</summary>
    public static WindowFrameUnit? GetFrameUnits(this WindowSpec spec) => spec.Node.Frame?.Unit;
    /// <summary>Reads the inclusive start boundary, retaining literal or bound offsets.</summary>
    public static WindowBound? GetFrameStart(this WindowSpec spec) => spec.Node.Frame?.Start;
    /// <summary>Reads the inclusive end boundary.</summary>
    public static WindowBound? GetFrameEnd(this WindowSpec spec) => spec.Node.Frame?.End;
    /// <summary>Reads the explicit frame exclusion, including the distinction between absent and NO OTHERS.</summary>
    public static WindowExclusion? GetExclude(this WindowSpec spec) => spec.Node.Frame?.Exclusion;

    /// <summary>Replaces the unit of the current frame, or removes the frame.</summary>
    public static WindowSpec WithFrameUnits(this WindowSpec spec, WindowFrameUnit? unit)
    {
        if (unit is null) return Changed(spec, spec.Node with { Frame = null }, spec.Captured);
        if (!Enum.IsDefined(unit.Value)) throw SqlSemanticBuilder.InvalidWindow("Unknown frame unit.");
        var frame = RequireFrame(spec) with { Unit = unit.Value };
        return Changed(spec, spec.Node with { Frame = frame }, spec.Captured);
    }

    /// <summary>Replaces the inclusive start boundary of an explicit frame.</summary>
    public static WindowSpec WithFrameStart(this WindowSpec spec, WindowBound start)
    {
        ArgumentNullException.ThrowIfNull(start);
        return Changed(spec, spec.Node with { Frame = RequireFrame(spec) with { Start = start } },
            ParameterValues.MergeCaptured(spec.Captured, start.Captured));
    }

    /// <summary>Replaces the inclusive end boundary of an explicit frame.</summary>
    public static WindowSpec WithFrameEnd(this WindowSpec spec, WindowBound end)
    {
        ArgumentNullException.ThrowIfNull(end);
        return Changed(spec, spec.Node with { Frame = RequireFrame(spec) with { End = end } },
            ParameterValues.MergeCaptured(spec.Captured, end.Captured));
    }

    /// <summary>Replaces or clears the exclusion of the existing frame.</summary>
    public static WindowSpec WithExclude(this WindowSpec spec, WindowExclusion? exclusion) =>
        exclusion is { } option ? spec.Exclude(option) :
        Changed(spec, spec.Node with { Frame = RequireFrame(spec) with { Exclusion = null } }, spec.Captured);

    /// <summary>Replaces the partition keys of the currently open inline OVER clause.</summary>
    public static Field<T> PartitionBy<T>(this Field<T> function, params IField[] fields)
    {
        var spec = function.GetWindowSpecification() ?? throw SqlSemanticBuilder.InvalidWindow("PARTITION BY requires an inline OVER clause.");
        return function.WithWindowSpecification(spec.PartitionBy(fields));
    }

    /// <summary>Evaluates a window function over the empty specification.</summary>
    public static Field<T> Over<T>(this Field<T> function) => function.Over(Sql.Window());
    /// <summary>Evaluates a window function using an unqualified query-local name.</summary>
    public static Field<T> Over<T>(this Field<T> function, string name) => function.Over(new SqlName([name]));
    /// <summary>Evaluates a window function using a structural query-local name.</summary>
    public static Field<T> Over<T>(this Field<T> function, SqlName name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.Segments.Length != 1) throw SqlSemanticBuilder.InvalidWindow("A window name must be unqualified.");
        var node = SqlSemanticBuilder.ApplyWindow(function.Node, Sql.Window().Node, NameOperations.QuotedAlias(name), function.TypeDescriptor);
        return new(function.Type, node, function.Captured);
    }

    private static WindowFrameNode RequireFrame(WindowSpec spec) => spec.Node.Frame ??
        throw SqlSemanticBuilder.InvalidWindow("This operand requires an explicit frame.");

    internal static WindowSpec Changed(WindowSpec original, WindowNode node, ParameterValues captures)
    {
        SqlSemanticBuilder.ValidateFrame(node);
        var kept = ModelCaptures.From(captures, [node]);
        if (original.DeclaredParent is { } parent) kept = ParameterValues.MergeCaptured(kept, parent.Captured);
        return new WindowSpec(node, kept, original.DeclaredParent);
    }
}
