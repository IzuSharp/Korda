// Independent SQL semantics informed by jOOQ 3.21.10 (Apache-2.0),
// WindowDefinitionImpl.accept and SelectQueryImpl.NO_SUPPORT_WINDOW_CLAUSE at 3c58109e7ab69772de75e640852935ee7e284177.
using System.Collections.Immutable;

namespace Korda.Orm;

// Resolve each name inside one SELECT. Sharing a single resolver for all OVER uses
// also gives the renderer a stable dependency order or a fully inline specification.
internal sealed class WindowResolver
{
    private readonly Dictionary<string, NamedWindowNode> definitions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, WindowNode> resolved = new(StringComparer.Ordinal);
    private readonly HashSet<string> visiting = new(StringComparer.Ordinal);
    private readonly List<NamedWindowNode> ordered = [];

    internal ImmutableArray<NamedWindowNode> Ordered { get; }

    internal WindowResolver(ImmutableArray<NamedWindowNode> windows)
    {
        foreach (var window in windows)
            if (!definitions.TryAdd(window.Name, window))
                throw new KordaOrmException("KORM-SCOPE-002", "Window", "A window name is declared twice in one SELECT.");
        foreach (var window in windows)
            Resolve(window.Name);
        Ordered = [.. ordered];
    }

    internal WindowNode Resolve(string name)
    {
        if (resolved.TryGetValue(name, out var cached)) return cached;
        if (!definitions.TryGetValue(name, out var definition))
            throw new KordaOrmException("KORM-SCOPE-001", "Window", "The name has no window declaration in this SELECT.");
        if (!visiting.Add(name))
            throw new KordaOrmException("KORM-SCOPE-001", "Window", "Cyclic window inheritance.");
        var result = Resolve(definition.Definition);
        visiting.Remove(name);
        resolved.Add(name, result);
        ordered.Add(definition);
        return result;
    }

    internal WindowNode Resolve(WindowNode child)
    {
        var result = child;
        if (child.BaseWindowName is string name)
        {
            var parent = Resolve(name);
            if (!child.Partition.IsEmpty || parent.Frame is not null || (!parent.Order.IsEmpty && !child.Order.IsEmpty))
                throw SqlSemanticBuilder.InvalidWindow("An inherited window cannot replace the partition or order, or extend a framed parent.");
            result = child with { Partition = parent.Partition, Order = child.Order.IsEmpty ? parent.Order : child.Order, BaseWindowName = null };
        }
        SqlSemanticBuilder.ValidateFrame(result);
        return result;
    }
}

internal static partial class QueryValidator
{
    static partial void ValidateWindows(SelectNode select, string path)
    {
        var resolver = new WindowResolver(select.Windows);
        foreach (var child in QueryExpressions.Children(select))
            Inspect(child);

        void Inspect(SqlNode node)
        {
            // A subquery declares its own window namespace.
            if (node is QueryNode or NestedMultisetNode or CteDefinitionNode) return;
            if (node is OverNode over)
            {
                var window = over.InlineWindow is { } inline ? resolver.Resolve(inline) : resolver.Resolve(over.WindowName!);
                SqlSemanticBuilder.ValidateWindowApplication(over.Function, window);
                foreach (var arg in QueryExpressions.Children(over.Function)) Inspect(arg);
                if (over.InlineWindow is not null) Inspect(over.InlineWindow);
                return;
            }
            if (node is WindowCallNode call)
            {
                if ((call.WindowName is null) == (call.InlineWindow is null))
                    throw SqlSemanticBuilder.InvalidWindow("A window call requires one named or inline OVER clause.");
                var window = call.InlineWindow is { } inline ? resolver.Resolve(inline) : resolver.Resolve(call.WindowName!);
                SqlSemanticBuilder.ValidateWindowApplication(call.Function, window);
                foreach (var arg in QueryExpressions.Children(call.Function)) Inspect(arg);
                foreach (var extra in QueryExpressions.Children(call).Skip(1)) Inspect(extra);
                return;
            }
            if (SqlSemanticBuilder.RequiresWindow(node))
                throw SqlSemanticBuilder.InvalidWindow("A window function requires OVER.");
            foreach (var child in QueryExpressions.Children(node))
                Inspect(child);
        }
    }
}
