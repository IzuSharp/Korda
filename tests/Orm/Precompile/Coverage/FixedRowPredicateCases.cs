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

internal static class FixedRowPredicateCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog, bool range)
    {
        var rows = catalog.Bindings.Where(row => row.OperationId == (range ? "row.range" : "row.compare"))
            .ToDictionary(row => row.DocumentationId, StringComparer.Ordinal);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "corpus"),
            new("sqlite", SqliteProfile.Create(), "corpus"), new("mysql", MySqlProfile.Create(0), "corpus"),
            new("maria", MariaDbProfile.Create(0), "corpus")];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string prefix = range ? "RowRanges" : "RowComparisons";
        int cases = range ? 24 : 36;
        for (int degree = 1; degree <= 22; degree++)
        {
            string path = Path.Combine(directory, $"{prefix}{degree:D2}.cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(item => item.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2 * cases || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != cases)
                throw new InvalidDataException($"Expected {cases} compiled and {cases} ordinary {prefix} cases of degree {degree}.");
            foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
            {
                var plan = site.Plan ?? throw new InvalidDataException($"Row{degree}: {site.Diagnostic}");
                var syntax = tree.GetRoot().FindNode(site.Site.SourceSpan);
                var method = syntax.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().First();
                var invocations = method.DescendantNodes().OfType<InvocationExpressionSyntax>().Where(invocation =>
                    invocation.Expression is MemberAccessExpressionSyntax access &&
                    (method.Identifier.ValueText.StartsWith(access.Name.Identifier.ValueText, StringComparison.Ordinal) ||
                        range && access.Name.Identifier.ValueText == "And")).ToArray();
                int endpoints = range && method.Identifier.ValueText.Contains("Then", StringComparison.Ordinal) ? 2 : 1;
                if (invocations.Length != endpoints) throw new InvalidDataException($"Missing an endpoint in {method.Identifier}.");
                foreach (var invocation in invocations)
                {
                    var invoked = (IMethodSymbol)model.GetSymbolInfo(invocation).Symbol!;
                    var symbol = (invoked.ReducedFrom ?? invoked).OriginalDefinition;
                    string id = symbol.GetDocumentationCommentId()!;
                    if (!rows.TryGetValue(id, out var row) || !catalog.Matches(symbol, row) ||
                        symbol.Arity != degree && !(range && symbol.Name == "And" && symbol.ContainingType.Name == "RowBetweenAnd"))
                        throw new InvalidDataException($"Wrong binding in {method.Identifier}: {id}");
                    seen.Add(id);
                }
                var templates = plan.Variants.Single().Templates;
                if (templates.Count != profiles.Length || profiles.Any(profile =>
                    !templates.TryGetValue(profile.Name, out var template) || (!range && !template.Sql.Contains(" WHERE ", StringComparison.Ordinal)) ||
                    template.Parameters.IsEmpty || template.Parameters.Any(parameter => parameter.Type != SqlTypes.NullableInt32.Descriptor) ||
                    template.Result?.Columns.Single().Type != (range ? SqlTypes.NullableBoolean.Descriptor : SqlTypes.Int32.Descriptor)))
                    throw new InvalidDataException($"Wrong profile, physical operand or result for {method.Identifier}");
            }
        }
        if (seen.Count != (range ? 595 : 792)) throw new InvalidDataException($"Found {seen.Count} distinct {prefix} bindings.");
    }
}
