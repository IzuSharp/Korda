using Korda.Orm.Compiler.Model;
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
        ExpressionSyntax select, IReadOnlyList<TextChange> scalar, TextChange? session, bool staticCall, bool filtered)
    {
        var edits = new List<TextChange>();
        void Edit(TextSpan span, string replacement) => edits.Add(new(span, replacement));
        if (session is { } edit) edits.Add(edit);
        if (staticCall)
        {
            Edit(original.Expression.Span, owner + ".Run");
            var argument = (ArgumentSyntax)select.Parent!;
            if (argument.NameColon is { } name) Edit(name.Name.Span, "field");
            if (!filtered)
            {
                // The plain scalar form stores the field directly. A filtered query owns all its clauses.
                RemoveSelect((InvocationExpressionSyntax)select, edits);
            }
        }
        else if (filtered)
        {
            Edit(new TextSpan(select.SpanStart, 0), owner + ".Run(");
            Edit(TextSpan.FromBounds(select.Span.End, original.ArgumentList.OpenParenToken.Span.End), ",");
        }
        else
        {
            var projection = (InvocationExpressionSyntax)select;
            Edit(projection.Expression.Span, owner + ".Run");
            Edit(TextSpan.FromBounds(projection.ArgumentList.CloseParenToken.SpanStart,
                original.ArgumentList.OpenParenToken.Span.End), ",");
        }
        foreach (var change in scalar) Edit(change.Span, change.NewText!);
        return Invocation(original, edits);
    }

    internal static (InvocationExpressionSyntax Terminal, LocalQueryReplacement Local) ReplaceLocal(
        InvocationExpressionSyntax terminal, string owner, LocalQueryRegion local, IReadOnlyList<TextChange> scalar,
        TextChange? session, bool staticCall, bool filtered)
    {
        var select = (InvocationExpressionSyntax)local.Initializer.Syntax;
        var initEdits = new List<TextChange>(scalar);
        if (!filtered) RemoveSelect(select, initEdits);
        var initializer = Parse(select, initEdits);
        var typeSpan = local.DeclaredType.GetLocation().GetLineSpan();
        string typeLines = new('\n', typeSpan.EndLinePosition.Line - typeSpan.StartLinePosition.Line);
        var argumentType = SyntaxFactory.ParseTypeName(owner + "." + typeLines + "Args");
        var edits = new List<TextChange> { new(terminal.Expression.Span, owner + ".Run") };
        if (session is { } edit) edits.Add(edit);
        if (staticCall)
        {
            if (((ArgumentSyntax)local.Use.Parent!).NameColon is { } name) edits.Add(new(name.Name.Span, "field"));
        }
        else edits.Add(new(new TextSpan(terminal.ArgumentList.OpenParenToken.Span.End, 0), local.Use.Identifier.Text + ", "));
        return (Invocation(terminal, edits), new(select, initializer, local.DeclaredType, argumentType, local.Span));
    }

    private static void RemoveSelect(InvocationExpressionSyntax select, List<TextChange> edits)
    {
        edits.Add(new(TextSpan.FromBounds(select.SpanStart, select.ArgumentList.OpenParenToken.Span.End), ""));
        if (select.ArgumentList.Arguments[0].NameColon is { } fieldName) edits.Add(new(fieldName.Span, ""));
        edits.Add(new(select.ArgumentList.CloseParenToken.Span, ""));
    }

    internal static ExpressionSyntax ReplaceWhole(InvocationExpressionSyntax original, string expression) =>
        Parse(original, [new(original.Span, expression)]);

    private static InvocationExpressionSyntax Invocation(InvocationExpressionSyntax original, List<TextChange> edits) =>
        Parse(original, edits) as InvocationExpressionSyntax ?? throw RewriteVerifier.Invalid("Invalid terminal replacement.");

    private static ExpressionSyntax Parse(ExpressionSyntax original, List<TextChange> edits)
    {
        var source = SourceText.From(original.ToString());
        var changes = edits.OrderBy(e => e.Span.Start).ThenBy(e => e.Span.Length).Select(change =>
        {
            var relative = new TextSpan(change.Span.Start - original.SpanStart, change.Span.Length);
            var lines = source.Lines.GetLinePositionSpan(relative);
            return new TextChange(relative, change.NewText + new string('\n', lines.End.Line - lines.Start.Line));
        });
        var changed = source.WithChanges(changes).ToString();
        var expression = SyntaxFactory.ParseExpression(changed, options: (CSharpParseOptions)original.SyntaxTree.Options);
        if (expression.ContainsDiagnostics) throw RewriteVerifier.Invalid("Invalid replacement expression.");
        // Keep line padding even when the removed Select wrapper occupied its own lines.
        return expression.WithLeadingTrivia(original.GetLeadingTrivia().AddRange(expression.GetLeadingTrivia()))
            .WithTrailingTrivia(expression.GetTrailingTrivia().AddRange(original.GetTrailingTrivia()));
    }
}
