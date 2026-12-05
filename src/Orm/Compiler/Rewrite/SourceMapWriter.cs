using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Rewrite;

internal static class SourceMapWriter
{
    private static readonly DiagnosticDescriptor ConflictingSource = new("ORMPC023", "Conflicting source provenance",
        "Conflicting source-map identity for '{0}'.", "Korda.Orm", DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static RebindException Conflict(Location location, string document) =>
        new(Diagnostic.Create(ConflictingSource, location, document), ConflictingSource.Id);

    internal static void VerifyChecksums(CSharpCompilation compilation, IReadOnlyDictionary<SyntaxTree, SourceText> originals)
    {
        if (originals.Count == 0) return;
        var resolver = compilation.Options.SourceReferenceResolver;
        string Document(string path, string original) =>
            resolver?.NormalizePath(path, original) ?? Path.GetFullPath(path, Path.GetDirectoryName(original)!);
        var generated = new Dictionary<string, SourceText>(StringComparer.Ordinal);
        foreach (var (tree, text) in originals)
        {
            var document = Document(tree.FilePath, tree.FilePath);
            if (!generated.TryAdd(document, text))
                throw Conflict(tree.GetRoot().GetLocation(), document);
        }

        // Only claims for a checksum we are about to synthesize belong to this verification.
        // Source-authored mappings between other documents retain ordinary Csc behavior.
        foreach (var tree in compilation.SyntaxTrees)
        {
            var root = tree.GetRoot();
            if (!root.ContainsDirectives) continue;
            foreach (var trivia in root.DescendantTrivia(node => node.ContainsDirectives))
            {
                if (trivia.GetStructure() is not PragmaChecksumDirectiveTriviaSyntax { IsActive: true } pragma ||
                    pragma.ContainsDiagnostics || !Guid.TryParse(pragma.Guid.ValueText, out var algorithm)) continue;
                var document = Document(pragma.File.ValueText, tree.FilePath);
                if (!generated.TryGetValue(document, out var text)) continue;
                if (algorithm != Guid.Parse(ChecksumAlgorithm(text)) ||
                    !Convert.ToHexString(text.GetChecksum().AsSpan()).Equals(pragma.Bytes.ValueText, StringComparison.OrdinalIgnoreCase))
                    throw Conflict(pragma.GetLocation(), document);
            }
        }
    }

    private static string ChecksumAlgorithm(SourceText text) => text.ChecksumAlgorithm switch
    {
        SourceHashAlgorithm.Sha1 => "{ff1816ec-aa5e-4d10-87f7-6f4963833460}",
        SourceHashAlgorithm.Sha256 => "{8829d00f-11b8-4213-878b-770e8597ac16}",
        _ => throw RewriteVerifier.Invalid("Unsupported source checksum algorithm.")
    };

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
        string algorithm = ChecksumAlgorithm(originalDebugText);
        string digest = Convert.ToHexString(originalDebugText.GetChecksum().AsSpan());
        var header = SyntaxFactory.ParseLeadingTrivia($"#pragma checksum {literal} \"{algorithm}\" \"{digest}\"\n#line 1 {literal}\n");
        return mapped.WithLeadingTrivia(header.AddRange(mapped.GetLeadingTrivia()));
    }
}
