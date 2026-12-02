using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Analysis;

// The catalogue supplies identities. Overload resolution and generic construction belong to Roslyn.
internal sealed class KnownMethodMatcher
{
    private readonly ILookup<(AssemblyIdentity, string), MethodBinding> declarations;
    private readonly Func<IMethodSymbol, MethodBinding, bool> signatureMatches;
    internal AssignmentWriteInputs? WriteInputs { get; }

    internal KnownMethodMatcher(IEnumerable<MethodBinding> bindings, Func<IMethodSymbol, MethodBinding, bool> signatureMatches)
    {
        declarations = bindings.ToLookup(binding => (binding.DeclaringAssembly, binding.DocumentationId));
        this.signatureMatches = signatureMatches;
    }

    internal KnownMethodMatcher(KnownMethodMatcher original, AssignmentWriteInputs writeInputs)
    {
        declarations = original.declarations;
        signatureMatches = original.signatureMatches;
        WriteInputs = writeInputs;
    }

    internal static IMethodSymbol Definition(IMethodSymbol method) =>
        (method.ReducedFrom ?? method).OriginalDefinition;

    internal (MethodBinding? Binding, string? Diagnostic) Match(IMethodSymbol method)
    {
        var definition = Definition(method);
        var id = definition.GetDocumentationCommentId();
        if (id is null) return (null, "ORMPC002");
        var rows = declarations[(definition.ContainingAssembly.Identity, id)].ToImmutableArray();
        if (rows.Length == 0) return (null, "ORMPC002");
        if (rows.Length != 1) return (null, "ORMPC026");
        var row = rows[0];
        return row.GenericArity == definition.Arity && signatureMatches(definition, row)
            ? (row, null) : (null, "ORMPC026");
    }
}
