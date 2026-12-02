using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class ForeignKeyDegreeCases
{
    private sealed record Case(string Group, string Method, string Source, string Symbol);

    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var cases = JsonSerializer.Deserialize<Case[]>(File.ReadAllBytes(Path.Combine(directory, "foreign-key-degrees.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var symbols = catalog.Bindings.ToDictionary(binding => binding.DocumentationId);
        var profiles = MathProfileCases.Profiles(false).Select(p => p with { Opportunistic = true }).ToImmutableArray();
        foreach (var group in cases.GroupBy(row => row.Group))
        {
            var path = Path.Combine(directory, group.Key + ".cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var declarations = tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single(c => c.Identifier.ValueText == group.Key)
                .Members.OfType<MethodDeclarationSyntax>().ToDictionary(m => m.Identifier.ValueText);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                Korda.Orm.SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2 * group.Count() || sites.Count(s => s.Site.Policy == Korda.Orm.SqlPrecompilePolicy.Off) != group.Count())
                throw new InvalidDataException("A compiled foreign-key declaration lost its ordinary control.");
            foreach (var row in group)
            {
                var declaration = declarations[row.Method];
                var candidates = declaration.DescendantNodes().OfType<InvocationExpressionSyntax>()
                    .Select(call => model.GetSymbolInfo(call).Symbol).OfType<IMethodSymbol>()
                    .Select(method => (method.ReducedFrom ?? method).OriginalDefinition)
                    .ToArray();
                bool bound = candidates.Any(method => method.GetDocumentationCommentId() == row.Symbol && catalog.Matches(method, symbols[row.Symbol]));
                var site = sites.Single(s => declaration.Span.Contains(s.Site.SourceSpan));
                if (!bound || site.Plan is null || site.Plan.Variants.Single().Templates.Count == 0)
                    throw new InvalidDataException($"{row.Source} requires {row.Symbol} and a compiled command: {site.Diagnostic}; " +
                        string.Join(", ", candidates.Where(m => m.Name is "ForeignKey" or "References").Select(m => m.GetDocumentationCommentId())));
            }
        }
    }
}
