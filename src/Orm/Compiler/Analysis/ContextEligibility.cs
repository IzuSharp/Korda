using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ContextEligibility
{
    internal static bool Allows(SemanticModel model, SyntaxNode terminal, CancellationToken token)
    {
        foreach (var ancestor in terminal.Ancestors())
        {
            if (ancestor is ConditionalAccessExpressionSyntax) return false;
            if (ancestor is AnonymousFunctionExpressionSyntax lambda &&
                model.GetTypeInfo(lambda, token).ConvertedType is INamedTypeSymbol { IsGenericType: true } type &&
                SymbolEqualityComparer.Default.Equals(type.OriginalDefinition,
                    model.Compilation.GetTypeByMetadataName("System.Linq.Expressions.Expression`1"))) return false;
        }
        return true;
    }
}
