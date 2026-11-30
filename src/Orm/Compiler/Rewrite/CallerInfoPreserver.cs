using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Rewrite;

internal static class CallerInfoPreserver
{
    internal static SyntaxNode Preserve(SemanticModel model, ExpressionSyntax original, ExpressionSyntax updated)
    {
        var arguments = model.GetOperation(original) switch
        {
            IInvocationOperation call => call.Arguments,
            IObjectCreationOperation creation => creation.Arguments,
            IPropertyReferenceOperation property => property.Arguments,
            _ => default
        };
        if (arguments.IsDefaultOrEmpty) return updated;
        foreach (var argument in arguments)
        {
            if (argument.ArgumentKind != ArgumentKind.DefaultValue || argument.Parameter is not { } parameter ||
                !parameter.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() is
                    "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute" or
                    "System.Runtime.CompilerServices.CallerFilePathAttribute" or
                    "System.Runtime.CompilerServices.CallerLineNumberAttribute" or
                    "System.Runtime.CompilerServices.CallerMemberNameAttribute")) continue;

            var value = argument.Value.ConstantValue;
            var token = (value.HasValue ? value.Value : null) switch
            {
                string text => SyntaxFactory.Literal(text),
                int line => SyntaxFactory.Literal(line),
                _ => throw RewriteVerifier.Invalid("Unknown implicit caller argument.")
            };
            var literal = SyntaxFactory.LiteralExpression(token.IsKind(SyntaxKind.StringLiteralToken)
                ? SyntaxKind.StringLiteralExpression : SyntaxKind.NumericLiteralExpression, token);
            var explicitArgument = SyntaxFactory.Argument(literal).WithNameColon(
                SyntaxFactory.NameColon(SyntaxFactory.IdentifierName(SyntaxFactory.ParseToken("@" + parameter.Name))));
            updated = updated switch
            {
                InvocationExpressionSyntax call => call.AddArgumentListArguments(explicitArgument),
                ObjectCreationExpressionSyntax creation => creation.AddArgumentListArguments(explicitArgument),
                ImplicitObjectCreationExpressionSyntax creation => creation.AddArgumentListArguments(explicitArgument),
                ElementAccessExpressionSyntax access => access.AddArgumentListArguments(explicitArgument),
                _ => throw RewriteVerifier.Invalid("Cannot preserve caller arguments in this syntax context.")
            };
        }
        return updated;
    }
}
