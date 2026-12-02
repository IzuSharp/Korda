using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class RowConstructionCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "rows"),
            new("sq", SqliteProfile.Create(), "rows"), new("my", MySqlProfile.Create(0), "rows"),
            new("ma", MariaDbProfile.Create(0), "rows")];
        var registered = catalog.Bindings.ToDictionary(binding => binding.DocumentationId, StringComparer.Ordinal);
        for (int degree = 0; degree <= 22; degree++)
        {
            string name = Path.Combine(directory, $"RowConstruction{degree:D2}");
            var expected = File.ReadLines(name + ".ids").ToHashSet(StringComparer.Ordinal);
            var text = SourceText.From(File.ReadAllText(name + ".cs"), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: name + ".cs");
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var sites = FluentFrontend.Analyze(compilation, tree, name + ".cs", Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            var methods = tree.GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
                .Single(type => type.Identifier.ValueText == "CompiledRowConstruction" + degree)
                .Members.OfType<MethodDeclarationSyntax>().ToArray();
            if (sites.Count(site => site.Site.Policy != SqlPrecompilePolicy.Off) != methods.Length ||
                sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != methods.Length + (degree == 0 ? 1 : 0))
                throw new InvalidDataException($"Lost a compiled or explicit ordinary terminal at degree {degree}.");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var method in methods)
            {
                foreach (var node in method.DescendantNodes().Where(node =>
                    node is InvocationExpressionSyntax or MemberAccessExpressionSyntax))
                {
                    IMethodSymbol? member = model.GetSymbolInfo(node).Symbol switch
                    {
                        IMethodSymbol invoked when node is InvocationExpressionSyntax => invoked.ReducedFrom ?? invoked,
                        IPropertySymbol property => property.GetMethod,
                        _ => null
                    };
                    if (member?.OriginalDefinition is not { } resolved ||
                        resolved.GetDocumentationCommentId() is not { } id || !expected.Contains(id)) continue;
                    if (!catalog.Matches(resolved, registered[id])) throw new InvalidDataException($"Wrong CLR receiver for {id}.");
                    seen.Add(id);
                }
            }
            if (!expected.SetEquals(seen))
                throw new InvalidDataException($"Missing row source endpoints at degree {degree}: {string.Join(", ", expected.Except(seen))}");

            foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
            {
                var templates = site.Plan?.Variants.Single().Templates ?? throw new InvalidDataException(site.Diagnostic?.ToString());
                if (profiles.Any(profile => !templates.TryGetValue(profile.Name, out var template) ||
                    template.Result?.Columns.Single().Type != SqlTypes.Int32.Descriptor))
                    throw new InvalidDataException($"Row {degree} has a missing profile or wrong physical result.");
            }
        }
    }
}
