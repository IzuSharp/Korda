using System.Collections.Immutable;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Metadata;

internal sealed record SchemaDiagnosticSource(INamedTypeSymbol Owner, string? Member)
{
    internal static InvalidDataException Invalid(string reason, INamedTypeSymbol? owner, string? member = null)
    {
        var error = CompiledSchemaReader.Invalid(reason);
        if (owner is not null) error.Data[typeof(SchemaDiagnosticSource)] = new SchemaDiagnosticSource(owner, member);
        return error;
    }

    internal static CompilerDiagnostic Describe(InvalidDataException error, CSharpCompilation compilation,
        IEnumerable<(string Path, SyntaxTree Tree)> sources, CancellationToken token)
    {
        var result = new CompilerDiagnostic("ORMPC007", ProtocolSeverity.Error, error.Message, null, null, null);
        if (error.Data[typeof(SchemaDiagnosticSource)] is not SchemaDiagnosticSource failure) return result;
        foreach (var (path, tree) in sources.OrderBy(s => s.Path, StringComparer.Ordinal))
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var access in tree.GetRoot(token).DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                if (failure.Member is not null && failure.Member != access.Name.Identifier.ValueText) continue;
                var owner = model.GetTypeInfo(access.Expression, token).Type ??
                    model.GetSymbolInfo(access.Expression, token).Symbol as INamedTypeSymbol;
                if (SymbolEqualityComparer.Default.Equals(owner, failure.Owner))
                    return result with { Source = Range(path, access) };
            }
        }
        return result;
    }

    internal static CompilerDiagnostic? UnknownMember(SemanticModel model, string path, ImmutableArray<Diagnostic> missing,
        ImmutableArray<CompiledSchemaModel> schemas, CancellationToken token)
    {
        if (schemas.IsEmpty) return null;
        foreach (var defect in missing)
        {
            if (defect.Id is not ("CS1061" or "CS0117")) continue;
            var root = model.SyntaxTree.GetRoot(token);
            var name = root.FindNode(defect.Location.SourceSpan, getInnermostNodeForTie: true);
            if (name.Parent is not MemberAccessExpressionSyntax access || name != access.Name ||
                access.Parent is InvocationExpressionSyntax invocation && invocation.Expression == access) continue;
            var owner = model.GetTypeInfo(access.Expression, token).Type ??
                model.GetSymbolInfo(access.Expression, token).Symbol as INamedTypeSymbol;
            if (owner is null || !schemas.Any(s => s.Members.Keys.Any(member =>
                    SymbolEqualityComparer.Default.Equals(member.ContainingType, owner)))) continue;
            return new("ORMPC007", ProtocolSeverity.Error, "The verified schema owner has no generated member named " +
                access.Name.Identifier.ValueText + ".", Range(path, access), null, null);
        }
        return null;
    }

    private static SourceRange Range(string path, SyntaxNode node)
    {
        var span = node.Span;
        var line = node.SyntaxTree.GetLineSpan(span).Span;
        return new(path, span.Start, span.Length, line.Start.Line + 1, line.Start.Character + 1,
            line.End.Line + 1, line.End.Character + 1);
    }
}
