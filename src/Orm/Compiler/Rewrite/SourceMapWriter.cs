using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Rewrite;

internal static class SourceMapWriter
{
    // The SDK compiles a copy under obj, so #line default and relative mapped documents must
    // continue to resolve against the user's original file, including after the final site.
    internal static SyntaxNode MapDocument(SyntaxNode root, SyntaxTree original, SourceText originalDebugText)
    {
        string path = original.FilePath;
        if (!Path.IsPathFullyQualified(path))
            throw RewriteVerifier.Invalid("A rewritten document requires its original absolute file path.");
        string literal = SymbolDisplay.FormatLiteral(path, quote: true);
        var directives = root.DescendantTrivia(descendIntoTrivia: true)
            .Where(t => t.GetStructure() is LineDirectiveTriviaSyntax or LineSpanDirectiveTriviaSyntax or PragmaChecksumDirectiveTriviaSyntax).ToArray();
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
                PragmaChecksumDirectiveTriviaSyntax checksum => checksum.File,
                _ => default
            };
            if (!file.IsKind(SyntaxKind.StringLiteralToken) || Path.IsPathFullyQualified(file.ValueText)) return before;
            string absolute = Path.GetFullPath(file.ValueText, Path.GetDirectoryName(path)!);
            return SyntaxFactory.Trivia((DirectiveTriviaSyntax)directive.ReplaceToken(file,
                SyntaxFactory.Literal(absolute).WithTriviaFrom(file)));
        });
        // Csc only sees the replacement under obj. Restore the original PDB document
        // checksum explicitly, using the exact original bytes and Csc's checksum algorithm.
        string algorithm = originalDebugText.ChecksumAlgorithm switch
        {
            SourceHashAlgorithm.Sha1 => "{ff1816ec-aa5e-4d10-87f7-6f4963833460}",
            SourceHashAlgorithm.Sha256 => "{8829d00f-11b8-4213-878b-770e8597ac16}",
            _ => throw RewriteVerifier.Invalid("Unsupported source checksum algorithm.")
        };
        string digest = Convert.ToHexString(originalDebugText.GetChecksum().AsSpan());
        var header = SyntaxFactory.ParseLeadingTrivia($"#pragma checksum {literal} \"{algorithm}\" \"{digest}\"\n#line 1 {literal}\n");
        return mapped.WithLeadingTrivia(header.AddRange(mapped.GetLeadingTrivia()));
    }
}
