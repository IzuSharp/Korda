using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Rewrite;

internal static class SourceMapWriter
{
    // The SDK compiles a copy under obj, so #line default and relative mapped documents must
    // continue to resolve against the user's original file, including after the final site.
    internal static SyntaxNode MapDocument(SyntaxNode root, SyntaxTree original)
    {
        string path = original.FilePath;
        if (!Path.IsPathFullyQualified(path))
            throw RewriteVerifier.Invalid("A rewritten document requires its original absolute file path.");
        string literal = SymbolDisplay.FormatLiteral(path, quote: true);
        var directives = root.DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.GetStructure() is LineDirectiveTriviaSyntax or LineSpanDirectiveTriviaSyntax).ToArray();
        var mapped = root.ReplaceTrivia(directives, (before, _) =>
        {
            var directive = before.GetStructure()!;
            if (directive is LineDirectiveTriviaSyntax line && line.Line.IsKind(SyntaxKind.DefaultKeyword))
            {
                int next = root.GetText().Lines.GetLineFromPosition(before.SpanStart).LineNumber + 2;
                return SyntaxFactory.ParseLeadingTrivia(FormattableString.Invariant($"#line {next} {literal}\n")).Single();
            }
            var file = directive switch
            {
                LineDirectiveTriviaSyntax number => number.File,
                LineSpanDirectiveTriviaSyntax range => range.File,
                _ => default
            };
            if (!file.IsKind(SyntaxKind.StringLiteralToken) || Path.IsPathFullyQualified(file.ValueText)) return before;
            string absolute = Path.GetFullPath(file.ValueText, Path.GetDirectoryName(path)!);
            return SyntaxFactory.Trivia((DirectiveTriviaSyntax)directive.ReplaceToken(file,
                SyntaxFactory.Literal(absolute).WithTriviaFrom(file)));
        });
        return mapped.WithLeadingTrivia(SyntaxFactory.ParseLeadingTrivia($"#line 1 {literal}\n").AddRange(mapped.GetLeadingTrivia()));
    }
}
