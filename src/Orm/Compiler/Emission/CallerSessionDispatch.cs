using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Emission;

internal static class CallerSessionDispatch
{
    internal static bool IsAvailable(Microsoft.CodeAnalysis.Compilation compilation, IAssemblySymbol execution,
        ImmutableArray<ProfileCandidate> candidates)
    {
        const string name = "Korda.Orm.Execution.OrmSession";
        var session = compilation.GetTypeByMetadataName(name);
        var profile = compilation.GetTypeByMetadataName("Korda.Orm.SqlProfile");
        if (session is null || profile?.ContainingAssembly.Name != "Korda.Orm.Contracts" ||
            !SymbolEqualityComparer.Default.Equals(session.ContainingAssembly, execution) || execution.Name != "Korda.Orm.Execution")
            return false;

        bool supported = session.GetMembers("MatchesCompiledProfile").OfType<IMethodSymbol>().Any(method =>
            Ordinary(method) && method.ReturnType.SpecialType == SpecialType.System_Boolean &&
            method.Parameters is [{ NullableAnnotation: NullableAnnotation.Annotated } actual,
                { NullableAnnotation: NullableAnnotation.NotAnnotated } candidate] &&
            SymbolEqualityComparer.Default.Equals(actual.Type, session) && SymbolEqualityComparer.Default.Equals(candidate.Type, profile));
        if (!supported) return false;

        foreach (var candidate in candidates)
        {
            var family = candidate.Profile.Family;
            var factory = compilation.GetTypeByMetadataName($"Korda.Orm.{family}Profile");
            if (factory is not { DeclaredAccessibility: Accessibility.Public, IsStatic: true } ||
                factory.ContainingAssembly.Name != "Korda.Orm.Dialects." + family ||
                !factory.GetMembers("Create").OfType<IMethodSymbol>().Any(method => Ordinary(method) &&
                    SymbolEqualityComparer.Default.Equals(method.ReturnType, profile) &&
                    (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb
                        ? method.Parameters is [{ Type.SpecialType: SpecialType.System_Int32 }]
                        : method.Parameters.IsEmpty)))
                return false;
        }
        return true;
    }

    private static bool Ordinary(IMethodSymbol method) =>
        method is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Public, IsStatic: true,
            IsGenericMethod: false, IsVararg: false, ReturnsByRef: false, ReturnsByRefReadonly: false } &&
        method.Parameters.All(parameter => parameter is { RefKind: RefKind.None, IsOptional: false, IsParams: false });
}
