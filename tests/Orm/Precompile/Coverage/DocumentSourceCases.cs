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

internal static class DocumentSourceCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        var records = new Dictionary<(string Family, string Symbol), string>();
        foreach (var family in new[] { "N02", "N03" })
            foreach (var entry in File.ReadLines(Path.Combine(directory, family + ".ids")))
            {
                var parts = entry.Split('\t');
                records.Add((family, parts[0]), parts[1]);
            }
        var missing = records.Keys.ToHashSet();
        VerifyTree(Path.Combine(directory, "InlineDocumentSources.cs.txt"), true);
        VerifyTree(Path.Combine(directory, "CompiledDocumentSources.cs"), false);
        if (missing.Count != 0) throw new InvalidDataException("Unexercised document-table declarations: " + string.Join(", ", missing));

        void VerifyTree(string path, bool inline)
        {
            var source = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(source, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var model = compilation.GetSemanticModel(tree);
            ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "documents"),
                new("sq", SqliteProfile.Create(), "documents", true), new("my", MySqlProfile.Create(0), "documents", true),
                new("ma", MariaDbProfile.Create(0), "documents", true)];
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 21) throw new InvalidDataException("Expected the complete document-table consumer.");
            foreach (var site in sites)
            {
                var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.ToString());
                var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First();
                string name = method.Identifier.ValueText;
                bool xml = name.Contains("Xml", StringComparison.Ordinal);
                string family = xml ? "N03" : "N02";
                var receiverOperations = plan.StructuralQuery?.ReceiverOperations ?? plan.StructuralInputQuery?.ReceiverOperations;
                if (inline)
                {
                    foreach (var call in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                    {
                        if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol symbol) continue;
                        var declaration = (symbol.ReducedFrom ?? symbol).OriginalDefinition;
                        if (declaration.GetDocumentationCommentId() is not { } id || !records.TryGetValue((family, id), out var operation)) continue;
                        var binding = catalog.Bindings.Single(b => b.DocumentationId == id);
                        if (!catalog.Matches(declaration, binding) ||
                            (receiverOperations?.GetValueOrDefault(call.Span) ?? binding.OperationId) != operation)
                            throw new InvalidDataException($"{name} lost its {family} receiver route for {id}.");
                        missing.Remove((family, id));
                    }
                }
                var templates = plan.Variants.Single().Templates;
                bool jsonb = name.Contains("Jsonb", StringComparison.Ordinal);
                if (!templates.ContainsKey("pg") || templates.ContainsKey("sq") ||
                    templates.ContainsKey("my") != (!xml && !jsonb) || templates.ContainsKey("ma") != (!xml && !jsonb))
                    throw new InvalidDataException($"{name} lost its document family boundary.");
                if (inline || !name.Contains("Ordinal", StringComparison.Ordinal)) continue;
                string profile = xml ? "pg" : "ma";
                string expected = xml ? "CAST(\"items\".\"v\" AS bigint)" : "CAST(`items`.`v` AS SIGNED)";
                if (!templates[profile].Sql.Contains(expected, StringComparison.Ordinal) ||
                    templates[profile].Result?.Columns is not [{ Alias: "v", Type.Id.Value: "int64" }])
                    throw new InvalidDataException($"{name} lost its Int64 ordinality projection on {profile}: {templates[profile].Sql}");
            }
        }
    }
}
