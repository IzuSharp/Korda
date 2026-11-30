using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Korda.Orm.Generation.Compatibility;
using static Korda.Orm.Generation.Diagnostics.OrmGeneratorDiagnostics;

namespace Korda.Orm.Generation.Discovery;

internal sealed record ReferencedMappings(ImmutableArray<string> Registrars, ImmutableHashSet<string> Rows, ImmutableArray<Diagnostic> Errors);

internal static class ReferencedMappingResolver
{
    private const string ExecutionAssembly = "Korda.Orm.Execution";
    private const string ExecutionNamespace = "Korda.Orm.Execution.";
    internal static ReferencedMappings Resolve(Compilation compilation, CancellationToken cancellation)
    {
        var assemblies = compilation.SourceModule.ReferencedAssemblySymbols.Add(compilation.Assembly);
        var execution = assemblies.FirstOrDefault(a => a.Identity.Name == ExecutionAssembly);
        if (execution is null)
            return new([], ImmutableHashSet<string>.Empty, []);

        var rowAttribute = execution.GetTypeByMetadataName(ExecutionNamespace + "CompiledRowAttribute");
        var rawAttribute = execution.GetTypeByMetadataName(ExecutionNamespace + "CompiledRawBindingsAttribute");
        var candidates = new Dictionary<string, List<Marker>>(StringComparer.Ordinal);
        var errors = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (var assembly in assemblies)
        {
            cancellation.ThrowIfCancellationRequested();
            foreach (var attribute in assembly.GetAttributes())
            {
                if (attribute.AttributeClass is null)
                    continue;
                bool row = SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, rowAttribute);
                if (!row && !SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, rawAttribute))
                    continue;
                var location = attribute.ApplicationSyntaxReference?.GetSyntax(cancellation).GetLocation() ?? Location.None;
                if (!TryRead(attribute, row, assembly, compilation, execution, out var key, out var marker))
                {
                    errors.Add(Diagnostic.Create(InvalidMarker, location,
                        $"Invalid compiled {(row ? "row" : "Raw bindings")} registrar in '{assembly.Identity.Name}'."));
                    continue;
                }
                if (!candidates.TryGetValue(key, out var group))
                    candidates.Add(key, group = []);
                group.Add(marker);
            }
        }

        var emitted = new HashSet<string>(StringComparer.Ordinal);
        var roots = ImmutableArray.CreateBuilder<string>();
        foreach (var pair in candidates.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            cancellation.ThrowIfCancellationRequested();
            if (pair.Value.Any(candidate => candidate.Identity != pair.Value[0].Identity))
            {
                errors.Add(Diagnostic.Create(InvalidMarker, Location.None,
                    $"Conflicting generated mapping identities for '{pair.Key}'."));
                continue;
            }
            var selected = pair.Value.OrderBy(candidate => candidate.Registrar, StringComparer.Ordinal).First();
            if (emitted.Add(selected.Registrar))
                roots.Add(selected.Registrar);
        }
        return new(roots.ToImmutable(), candidates.Keys.Where(k => k.StartsWith("clr1;", StringComparison.Ordinal)).ToImmutableHashSet(StringComparer.Ordinal), errors.ToImmutable());
    }

    private static bool TryRead(AttributeData attribute, bool row, IAssemblySymbol producer,
        Compilation compilation, IAssemblySymbol execution, out string key, out Marker marker)
    {
        key = string.Empty;
        marker = default;
        var arguments = attribute.ConstructorArguments;
        int index = row ? 1 : 0;
        if (arguments.Length != index + 2 || arguments[index].Value is not INamedTypeSymbol registrar ||
            arguments[index + 1].Value is not string identity || !(row ? IsDigest(identity) : ValidInventory(identity)) ||
            !Closed(registrar) || !PublicChain(registrar) || !registrar.IsStatic ||
            !registrar.GetMembers("EnsureRegistered").OfType<IMethodSymbol>().Any(ValidMethod))
            return false;

        // The closed Row registrar is supplied by Execution itself. DTO and Raw registrars
        // are emitted into the assembly making the claim.
        bool builtIn = row && SymbolEqualityComparer.Default.Equals(registrar.ContainingAssembly, execution)
            && registrar.ContainingType is null && registrar.Name == "RowMappings"
            && registrar.ContainingNamespace.ToDisplayString() == "Korda.Orm.Execution";
        if (!builtIn && !SymbolEqualityComparer.Default.Equals(registrar.ContainingAssembly, producer))
            return false;

        if (row)
        {
            if (arguments[0].Value is not INamedTypeSymbol result || !Closed(result))
                return false;
            if (builtIn && (!ResultUsageDiscovery.IsBuiltInRow(result) ||
                !Enumerable.SequenceEqual<ITypeSymbol>(result.TypeArguments, registrar.TypeArguments, SymbolEqualityComparer.Default)))
                return false;
            key = PortableTypeIdentity.FromSymbol(result);
        }
        else
            key = "Raw bindings " + identity;
        if (!compilation.IsSymbolAccessibleWithin(registrar, compilation.Assembly))
            return false;
        marker = new Marker(identity, registrar.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        return true;
    }

    private static bool ValidMethod(IMethodSymbol method) => method.MethodKind == MethodKind.Ordinary
        && method.IsStatic && !method.IsAbstract && method.DeclaredAccessibility == Accessibility.Public
        && !method.IsGenericMethod && method.ReturnsVoid && method.Parameters.IsEmpty;

    private static bool PublicChain(INamedTypeSymbol type) => type.DeclaredAccessibility == Accessibility.Public
        && (type.ContainingType is null || PublicChain(type.ContainingType));

    private static bool Closed(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => Closed(array.ElementType),
        INamedTypeSymbol named => !named.IsUnboundGenericType && named.TypeKind != TypeKind.Error
            && (named.ContainingType is null || Closed(named.ContainingType)) && named.TypeArguments.All(Closed),
        _ => false
    };

    private const string RawInventoryPrefix = "raw-bindings-v1:";
    private static bool ValidInventory(string value) => value.StartsWith(RawInventoryPrefix, StringComparison.Ordinal)
        && IsDigest(value.Substring(RawInventoryPrefix.Length));

    private static bool IsDigest(string value) => value.Length == 64
        && value.All(c => c is >= 'a' and <= 'f' or >= '0' and <= '9');

    private readonly record struct Marker(string Identity, string Registrar);
}
