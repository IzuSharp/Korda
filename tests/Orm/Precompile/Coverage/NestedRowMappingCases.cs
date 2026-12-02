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

internal static class NestedRowMappingCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "rows"),
            new("sq", SqliteProfile.Create(), "rows"), new("my", MySqlProfile.Create(0), "rows"),
            new("ma", MariaDbProfile.Create(0), "rows")];
        for (int degree = 0; degree <= 22; degree++)
        {
            string prefix = Path.Combine(directory, $"NestedSources{degree:D2}");
            string id = File.ReadAllText(prefix + ".id").Trim();
            var binding = catalog.Bindings.Single(row => row.DocumentationId == id && row.OperationId == "row.static-mapping");
            var text = SourceText.From(File.ReadAllText(prefix + ".cs"), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: prefix + ".cs");
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var calls = tree.GetCompilationUnitRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Where(call => call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Mapping" } &&
                    call.Ancestors().OfType<ClassDeclarationSyntax>().First().Identifier.ValueText.StartsWith("Compiled", StringComparison.Ordinal));
            var symbol = (IMethodSymbol)model.GetSymbolInfo(calls.Single()).Symbol!;
            if (!catalog.Matches((symbol.ReducedFrom ?? symbol).OriginalDefinition, binding))
                throw new InvalidDataException($"Nested mapping degree {degree} selected the wrong Row receiver.");

            var sites = FluentFrontend.Analyze(compilation, tree, prefix + ".cs", Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != 1)
                throw new InvalidDataException($"Missing ordinary row constructor at degree {degree}.");
            var compiled = sites.Single(site => site.Site.Policy != SqlPrecompilePolicy.Off);
            var variants = compiled.Plan?.Variants.Single().Templates ?? throw new InvalidDataException(compiled.Diagnostic?.ToString());
            if (profiles.Any(p => !variants.ContainsKey(p.Name)) || compiled.Plan!.DtoProjection?.OutputFields is not
                [{ Member.Nested.Kind: "RequiredRow" }])
                throw new InvalidDataException($"Degree {degree} lost its generated constructor or a provider template.");
        }
    }
}
