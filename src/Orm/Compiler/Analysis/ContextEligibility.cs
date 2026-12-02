using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ContextEligibility
{
    internal static IOperation? UnprovedCapture(IInvocationOperation terminal)
    {
        // A late-bound call or a reference borrowed from a ref-like receiver has
        // no proved by-value capture. Keep that evaluation in the original method.
        foreach (var op in terminal.Descendants())
        {
            if (op is IDynamicInvocationOperation or IDynamicIndexerAccessOperation or IDynamicMemberReferenceOperation or
                IFunctionPointerInvocationOperation) return op;
            if (op is IInvocationOperation { Instance.Type.IsRefLikeType: true } call &&
                (call.TargetMethod.ReturnsByRef || call.TargetMethod.ReturnsByRefReadonly)) return op;
            if (op is IPropertyReferenceOperation { Instance.Type.IsRefLikeType: true } property &&
                (property.Property.ReturnsByRef || property.Property.ReturnsByRefReadonly)) return op;
        }
        for (var parent = terminal.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation) break;
            if (parent is IDynamicInvocationOperation or IDynamicIndexerAccessOperation) return parent;
        }
        return null;
    }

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
