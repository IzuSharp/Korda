using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Korda.Orm.Generation.Analysis;
using Korda.Orm.Generation.Compatibility;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Generation.Discovery;

// Propagate only an open result demanded by a recognized operation through resolved
// source calls. An unrelated generic type argument says nothing about a row mapping.
internal static class GenericRowDemandGraph
{
    private sealed record Call(IMethodSymbol? Caller, IMethodSymbol Target, Location Location);
    private sealed record Demand(IMethodSymbol Method, ITypeSymbol Row,
        ImmutableDictionary<IMethodSymbol, int> Depths);

    internal static ImmutableArray<ResultDemand> Resolve(Compilation compilation, CancellationToken cancellation)
    {
        var calls = new Dictionary<IMethodSymbol, List<Call>>(SymbolEqualityComparer.Default);
        var pending = new Queue<Demand>();
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var node in tree.GetRoot(cancellation).DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                cancellation.ThrowIfCancellationRequested();
                if (model.GetOperation(node, cancellation) is not IInvocationOperation invocation)
                    continue;
                var target = invocation.TargetMethod;
                var caller = model.GetEnclosingSymbol(node.SpanStart, cancellation) as IMethodSymbol;
                if (caller is not null)
                    foreach (var result in ResultUsageDiscovery.ResultTypes(invocation))
                        if (result.TypeKind != TypeKind.Dynamic && !PortableTypeIdentity.Closed(result))
                            pending.Enqueue(new(caller.OriginalDefinition, result,
                                ImmutableDictionary.Create<IMethodSymbol, int>(SymbolEqualityComparer.Default)));
                if (target.DeclaringSyntaxReferences.IsEmpty || !(target.IsGenericMethod || target.ContainingType.IsGenericType))
                    continue;
                var definition = target.OriginalDefinition;
                if (!calls.TryGetValue(definition, out var sites))
                    calls.Add(definition, sites = new());
                sites.Add(new(caller?.OriginalDefinition, target, node.GetLocation()));
            }
        }

        var rows = ImmutableArray.CreateBuilder<ResultDemand>();
        var closed = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var visited = new Dictionary<IMethodSymbol, HashSet<ITypeSymbol>>(SymbolEqualityComparer.Default);
        while (pending.Count != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            var demand = pending.Dequeue();
            if (!calls.TryGetValue(demand.Method, out var sites)) continue;
            int depth = Depth(demand.Row);
            // A recursive edge that wraps T into successively deeper containers has no
            // finite set of closed mappings. Direct callers still seed their known rows.
            if (demand.Depths.TryGetValue(demand.Method, out var previous) && depth > previous) continue;
            if (!visited.TryGetValue(demand.Method, out var seen))
                visited.Add(demand.Method, seen = new(SymbolEqualityComparer.Default));
            if (!seen.Add(demand.Row)) continue;
            var path = demand.Depths.SetItem(demand.Method, depth);
            foreach (var site in sites)
            {
                var type = Substitute(demand.Row, site.Target, compilation);
                if (type.TypeKind == TypeKind.Dynamic || PortableTypeIdentity.Closed(type))
                {
                    if (closed.Add(type) && TerminalMappingAnalyzer.Analyze(type, compilation, site.Location) is { } result)
                        rows.Add(result);
                }
                else if (site.Caller is not null)
                    pending.Enqueue(new(site.Caller, type, path));
            }
        }
        return rows.ToImmutable();
    }

    private static int Depth(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => 1 + Depth(array.ElementType),
        INamedTypeSymbol named when !named.TypeArguments.IsEmpty => 1 + named.TypeArguments.Max(Depth),
        _ => 0
    };

    private static ITypeSymbol Substitute(ITypeSymbol type, IMethodSymbol method, Compilation compilation)
    {
        if (type is ITypeParameterSymbol parameter)
        {
            if (SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, method.OriginalDefinition))
                return method.TypeArguments[parameter.Ordinal];
            for (var owner = method.ContainingType; owner is not null; owner = owner.ContainingType)
                if (SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, owner.OriginalDefinition))
                    return owner.TypeArguments[parameter.Ordinal];
            return type;
        }
        if (type is IArrayTypeSymbol array)
            return compilation.CreateArrayTypeSymbol(Substitute(array.ElementType, method, compilation), array.Rank, type.NullableAnnotation);
        if (type is not INamedTypeSymbol named) return type;
        var definition = named.ConstructedFrom;
        if (named.ContainingType is { IsGenericType: true } parent &&
            Substitute(parent, method, compilation) is INamedTypeSymbol outer)
            definition = outer.GetTypeMembers(named.Name, named.Arity).Single();
        var result = named.Arity == 0 ? definition :
            definition.Construct(named.TypeArguments.Select(arg => Substitute(arg, method, compilation)).ToArray());
        return result.WithNullableAnnotation(named.NullableAnnotation);
    }
}
