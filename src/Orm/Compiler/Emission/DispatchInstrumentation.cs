using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Emission;

internal readonly record struct DispatchInstrumentation(string Hit, string Miss)
{
    internal static DispatchInstrumentation For(Microsoft.CodeAnalysis.Compilation compilation)
    {
        const string name = "Korda.Orm.Execution.CompiledDispatchMetrics";
        var type = compilation.GetTypeByMetadataName(name);
        if (type is not { ContainingAssembly.Name: "Korda.Orm.Execution", DeclaredAccessibility: Accessibility.Public, IsStatic: true } ||
            !Provides("RecordHit") || !Provides("RecordProfileMiss")) return new("", "");
        return new($"global::{name}.RecordHit();", $"global::{name}.RecordProfileMiss();");

        bool Provides(string method) => type.GetMembers(method).OfType<IMethodSymbol>().Any(symbol =>
            symbol is { IsStatic: true, IsGenericMethod: false, DeclaredAccessibility: Accessibility.Public,
                ReturnsVoid: true, Parameters.Length: 0 });
    }
}
