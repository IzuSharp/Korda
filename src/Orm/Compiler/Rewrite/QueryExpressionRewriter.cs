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
        InvocationExpressionSyntax select, InvocationExpressionSyntax? capture, InvocationExpressionSyntax session, bool staticCall)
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
        if (staticCall)
        {
            Edit(original.Expression.Span, owner + ".Run");
            var argument = (ArgumentSyntax)select.Parent!;
            if (capture is null)
            {
                // Remove the structural constant and its separator. The remaining session
                // keeps its exact source span and is evaluated once.
                var args = original.ArgumentList.Arguments;
                var separator = args.GetSeparator(0).Span;
                Edit(args[0] == argument ? TextSpan.FromBounds(argument.SpanStart, separator.End)
                    : TextSpan.FromBounds(separator.Start, argument.Span.End), "");
            }
            else
            {
                // Keep the original static argument order, even when the named session
                // occurs first. Only the query argument changes into its captured token.
                if (argument.NameColon is { } name) Edit(name.Name.Span, "field");
                Edit(TextSpan.FromBounds(select.SpanStart, capture.SpanStart), "");
                Edit(capture.Expression.Span, owner + ".Capture");
                Edit(TextSpan.FromBounds(capture.Span.End, select.Span.End), "");
            }
        }
        else if (capture is null)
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
