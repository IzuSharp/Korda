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
        InvocationExpressionSyntax select, IReadOnlyList<TextChange> scalar, TextChange? session, bool staticCall)
    {
        var source = SourceText.From(original.ToString());
        var edits = new List<TextChange>();
        void Edit(TextSpan span, string replacement)
        {
            var relative = new TextSpan(span.Start - original.SpanStart, span.Length);
            var range = source.Lines.GetLinePositionSpan(relative);
            edits.Add(new(relative, replacement + new string('\n', range.End.Line - range.Start.Line)));
        }
        if (session is { } edit) Edit(edit.Span, edit.NewText!);
        if (staticCall)
        {
            Edit(original.Expression.Span, owner + ".Run");
            var argument = (ArgumentSyntax)select.Parent!;
            if (argument.NameColon is { } name) Edit(name.Name.Span, "field");
            // Retain checked/unchecked and parenthesized contexts surrounding the field.
            Edit(TextSpan.FromBounds(select.SpanStart, select.ArgumentList.OpenParenToken.Span.End), "");
            if (select.ArgumentList.Arguments[0].NameColon is { } fieldName) Edit(fieldName.Span, "");
            Edit(select.ArgumentList.CloseParenToken.Span, "");
        }
        else
        {
            Edit(select.Expression.Span, owner + ".Run");
            Edit(TextSpan.FromBounds(select.ArgumentList.CloseParenToken.SpanStart,
                original.ArgumentList.OpenParenToken.Span.End), ",");
        }
        foreach (var change in scalar) Edit(change.Span, change.NewText!);
        var changed = source.WithChanges(edits.OrderBy(e => e.Span.Start).ThenBy(e => e.Span.Length)).ToString();
        return SyntaxFactory.ParseExpression(changed, options: (CSharpParseOptions)original.SyntaxTree.Options)
            is InvocationExpressionSyntax { ContainsDiagnostics: false } replacement
            ? replacement.WithTriviaFrom(original) : throw RewriteVerifier.Invalid("Invalid replacement expression.");
    }
}
