using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Rewrite;

internal static class QueryExpressionRewriter
{
    // Apply every span against the original document. Preserve the caller's complete value,
    // type, connection and session argument syntax (including named arguments and conversions).
    internal static InvocationExpressionSyntax Replace(InvocationExpressionSyntax original, string owner,
        InvocationExpressionSyntax select, InvocationExpressionSyntax? capture, InvocationExpressionSyntax session)
    {
        var source = SourceText.From(original.ToString());
        var edits = new List<TextChange>();
        void Edit(TextSpan span, string replacement)
        {
            var relative = new TextSpan(span.Start - original.SpanStart, span.Length);
            var range = source.Lines.GetLinePositionSpan(relative);
            edits.Add(new(relative, replacement + new string('\n', range.End.Line - range.Start.Line)));
        }
        Edit(session.Expression.Span, owner + ".Open");
        if (capture is null)
            Edit(original.Expression.Span, owner + ".Run");
        else
        {
            Edit(select.Expression.Span, owner + ".Run");
            Edit(capture.Expression.Span, owner + ".Capture");
            Edit(TextSpan.FromBounds(select.ArgumentList.CloseParenToken.SpanStart,
                original.ArgumentList.OpenParenToken.Span.End), ",");
        }
        var changed = source.WithChanges(edits.OrderBy(e => e.Span.Start)).ToString();
        return SyntaxFactory.ParseExpression(changed, options: (CSharpParseOptions)original.SyntaxTree.Options)
            is InvocationExpressionSyntax { ContainsDiagnostics: false } replacement
            ? replacement.WithTriviaFrom(original) : throw RewriteVerifier.Invalid("Invalid replacement expression.");
    }
}
