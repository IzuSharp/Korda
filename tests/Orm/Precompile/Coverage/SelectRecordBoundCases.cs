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

internal static class SelectRecordBoundCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var path = Path.Combine(directory, "SelectRecordBounds.cs");
        var source = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var model = compilation.GetSemanticModel(tree);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "select-record"),
            new("sq", SqliteProfile.Create(), "select-record"), new("my", MySqlProfile.Create(0), "select-record"),
            new("ma", MariaDbProfile.Create(0), "select-record")];
        var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, profiles, catalog.Bindings, catalog.Matches, default);
        var targets = new HashSet<string>(StringComparer.Ordinal);
        var producers = 0;
        foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
        {
            var syntax = site.Site.Root.Syntax;
            var target = syntax.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
            if (syntax.Ancestors().OfType<LocalDeclarationStatementSyntax>().Any())
            {
                if (site.Plan is null && site.Diagnostic?.Code != "ORMPC012")
                    throw new InvalidDataException($"Unexpected record producer diagnostic in {target}: {site.Diagnostic}");
                producers++;
                continue;
            }
            var templates = site.Plan?.Variants.Single().Templates;
            if (templates is null || profiles.Any(profile => !templates.ContainsKey(profile.Name)) || !targets.Add(target))
                throw new InvalidDataException($"Missing SELECT range or record shape templates in {target}: {site.Diagnostic}");
            if (target is "Two" or "Empty")
            {
                var access = syntax.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Single(m => m.Name.Identifier.ValueText == "Fields");
                var property = (IPropertySymbol)model.GetSymbolInfo(access).Symbol!;
                CheckBinding(property.OriginalDefinition.GetMethod!, "metadata.record.ordered-fields");
            }
            else
            {
                var calls = syntax.DescendantNodes().OfType<InvocationExpressionSyntax>()
                    .Select(call => (IMethodSymbol?)model.GetSymbolInfo(call).Symbol).OfType<IMethodSymbol>();
                var stage = calls.Single(call => call.Name == "And");
                if (stage.Parameters is not [var parameter] || parameter.Type.ToDisplayString() != "Korda.Orm.DynamicRecord")
                    throw new InvalidDataException($"The SELECT range in {target} did not end in the original record ABI.");
                var start = calls.Single(call => target.StartsWith(call.Name, StringComparison.Ordinal) &&
                    call.Name is "BetweenSymmetric" or "NotBetween" or "NotBetweenSymmetric");
                CheckBinding((start.ReducedFrom ?? start).OriginalDefinition, "subquery.range");
                CheckBinding(stage.OriginalDefinition, "subquery.range");
            }
        }
        if (producers != 9 || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != 17 ||
            !targets.SetEquals(["Two", "Empty", "BetweenSymmetricRecord", "BetweenSymmetricSelect", "NotBetweenRecord",
                "NotBetweenSelect", "NotBetweenSymmetricRecord", "NotBetweenSymmetricSelect"]))
            throw new InvalidDataException("Missing a SELECT range receiver, record descriptor or ordinary control.");

        void CheckBinding(IMethodSymbol symbol, string operation)
        {
            var binding = catalog.Bindings.Single(row => row.DocumentationId == symbol.GetDocumentationCommentId());
            if (binding.OperationId != operation || !catalog.Matches(symbol, binding))
                throw new InvalidDataException($"Incorrect source mapping for {symbol} to {operation}");
        }
    }
}
