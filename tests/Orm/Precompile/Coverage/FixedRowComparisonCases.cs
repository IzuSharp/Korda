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

internal static class FixedRowComparisonCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var rows = catalog.Bindings.Where(row => row.OperationId == "row.compare")
            .ToDictionary(row => row.DocumentationId, StringComparer.Ordinal);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "corpus"),
            new("sqlite", SqliteProfile.Create(), "corpus"), new("mysql", MySqlProfile.Create(0), "corpus"),
            new("maria", MariaDbProfile.Create(0), "corpus")];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int degree = 1; degree <= 22; degree++)
        {
            string path = Path.Combine(directory, $"RowComparisons{degree:D2}.cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(item => item.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 72 || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != 36)
                throw new InvalidDataException($"Expected 36 compiled and 36 ordinary comparisons of degree {degree}.");
            foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
            {
                var plan = site.Plan ?? throw new InvalidDataException($"Row{degree}: {site.Diagnostic}");
                var syntax = tree.GetRoot().FindNode(site.Site.SourceSpan);
                var method = syntax.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().First();
                var comparison = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Single(invocation =>
                    invocation.Expression is MemberAccessExpressionSyntax access &&
                    method.Identifier.ValueText.StartsWith(access.Name.Identifier.ValueText, StringComparison.Ordinal));
                var symbol = ((IMethodSymbol)model.GetSymbolInfo(comparison).Symbol!).ReducedFrom!.OriginalDefinition;
                string id = symbol.GetDocumentationCommentId()!;
                if (symbol.Arity != degree || !rows.TryGetValue(id, out var row) || !catalog.Matches(symbol, row) || !seen.Add(id))
                    throw new InvalidDataException($"Wrong comparison in {method.Identifier}: {id}");
                var templates = plan.Variants.Single().Templates;
                if (templates.Count != profiles.Length || profiles.Any(profile =>
                    !templates.TryGetValue(profile.Name, out var template) || !template.Sql.Contains(" WHERE ", StringComparison.Ordinal) ||
                    template.Parameters.IsEmpty || template.Parameters.Any(parameter => parameter.Type != SqlTypes.NullableInt32.Descriptor) ||
                    template.Result?.Columns.Single().Type != SqlTypes.Int32.Descriptor))
                    throw new InvalidDataException($"Wrong profile, physical operand or result for {id}");
            }
        }
        if (seen.Count != 792) throw new InvalidDataException($"Found {seen.Count} fixed-row comparison bindings.");
    }
}
