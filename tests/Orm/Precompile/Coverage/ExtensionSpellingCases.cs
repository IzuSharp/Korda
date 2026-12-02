using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;

internal static class ExtensionSpellingCases
{
    internal static void Verify(IEnumerable<IMethodSymbol> declared)
    {
        var catalog = MethodBindingCatalog.Core;
        var matcher = new KnownMethodMatcher(catalog.Bindings, catalog.Matches);
        var failures = new List<string>();
        int extensionCount = 0, genericCount = 0;
        foreach (var method in declared.Where(s => s.IsExtensionMethod))
        {
            ++extensionCount;
            var reduced = method.ReduceExtensionMethod(method.Parameters[0].Type);
            var direct = matcher.Match(method);
            if (reduced is null || direct.Binding is null || matcher.Match(reduced).Binding != direct.Binding ||
                reduced.Parameters.Length != method.Parameters.Length - 1 ||
                !reduced.Parameters.Select(p => p.Name).SequenceEqual(method.Parameters.Skip(1).Select(p => p.Name)))
                failures.Add(method.GetDocumentationCommentId()!);
            if (method.IsGenericMethod) ++genericCount;
        }
        if (failures.Count != 0)
            throw new InvalidDataException("Static and reduced CLR extension identity or argument names differ: " + string.Join(", ", failures.Take(12)));
        Console.WriteLine($"Verified static and reduced declarations and parameter names for {extensionCount} SQL extension overloads, including {genericCount} generic definitions.");
    }
}
