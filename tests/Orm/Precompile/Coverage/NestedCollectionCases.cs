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

internal static class NestedCollectionCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "rows"),
            new("sq", SqliteProfile.Create(), "rows"), new("my", MySqlProfile.Create(0), "rows"),
            new("ma", MariaDbProfile.Create(0), "rows")];
        for (int degree = 0; degree <= 22; degree++)
        {
            string prefix = Path.Combine(directory, $"NestedSources{degree:D2}");
            var expected = File.ReadLines(prefix + ".ids").ToHashSet(StringComparer.Ordinal);
            string path = prefix + ".cs";
            var source = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(source, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            int ordinary = 0;
            foreach (var site in sites)
            {
                var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First();
                if (method.Identifier.ValueText == "Mapping") continue;
                if (site.Site.Policy == SqlPrecompilePolicy.Off) { ordinary++; continue; }
                var call = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Single(c =>
                    c.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "MultisetAgg" or "MultisetAggDistinct" });
                var symbol = ((IMethodSymbol)model.GetSymbolInfo(call).Symbol!).OriginalDefinition;
                var operation = symbol.Name == "MultisetAgg" ? "nested.multiset-agg" : "nested.multiset-agg-distinct";
                var binding = catalog.Bindings.Single(b => b.OperationId == operation && catalog.Matches(symbol, b));
                if (!expected.Remove(binding.DocumentationId))
                    throw new InvalidDataException($"Unexpected degree {degree} method {binding.DocumentationId}.");
                var templates = site.Plan?.Variants.Single().Templates ?? throw new InvalidDataException(site.Diagnostic?.ToString());
                foreach (var profile in profiles)
                    if (!templates.TryGetValue(profile.Name, out var template) ||
                        template.Result?.Members is not [{ Name: "Items", Kind: ResultMemberKind.Collection, Nested: { } nested }] ||
                        nested.JsonMembers.Length != (degree == 0 ? 2 : degree) || nested.JsonMembers.Any(cell => cell.LogicalType != SqlTypes.Int32.Descriptor))
                        throw new InvalidDataException($"{operation} degree {degree} lost its physical collection layout on {profile.Name}.");
            }
            if (ordinary != (degree == 0 ? 4 : 2) || expected.Count != 0)
                throw new InvalidDataException($"Incomplete ordinary or compiled collection coverage at degree {degree}.");
        }
    }
}
