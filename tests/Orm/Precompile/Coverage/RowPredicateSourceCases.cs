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

internal static class RowPredicateSourceCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(directory, "RowPredicateModels.cs");
        var expected = File.ReadLines(Path.Combine(directory, "RowPredicateModels.ids")).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var methods = new HashSet<string>(StringComparer.Ordinal);
        var source = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var model = compilation.GetSemanticModel(tree);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "row-model"),
            new("sq", SqliteProfile.Create(), "row-model"), new("my", MySqlProfile.Create(0), "row-model"),
            new("ma", MariaDbProfile.Create(0), "row-model")];
        var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 38 || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != 19)
            throw new InvalidDataException("The nineteen predicate and row-model queries require corresponding ordinary controls.");
        foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
        {
            var variants = site.Plan?.Variants.Single().Templates ?? throw new InvalidDataException(site.Diagnostic?.ToString());
            if (profiles.Any(profile => !variants.ContainsKey(profile.Name)))
                throw new InvalidDataException("A row predicate or getter did not produce the required templates.");
            var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First();
            methods.Add(method.Identifier.ValueText);
            foreach (var operand in method.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                var symbol = model.GetSymbolInfo(operand).Symbol;
                var original = symbol switch { IPropertySymbol property => property.GetMethod, IMethodSymbol function => function.ReducedFrom ?? function, _ => null };
                if (original?.OriginalDefinition.GetDocumentationCommentId() is not { } id || !expected.Contains(id)) continue;
                var binding = catalog.Bindings.Single(b => b.DocumentationId == id);
                if (!catalog.Matches(original.OriginalDefinition, binding)) throw new InvalidDataException("Incorrect member " + id);
                seen.Add(id);
            }
        }
        if (!seen.SetEquals(expected) || !methods.SetEquals(["ConverseGt", "ConverseGe", "ConverseLt", "ConverseLe",
            "ConverseScalarGt", "ConverseScalarGe", "ConverseScalarLt", "ConverseScalarLe", "OverlapFields", "OverlapValues", "OverlapRow", "NullModel", "NotNullModel", "MultisetTable", "NestedFieldModel",
            "AggregateModel", "DistinctAggregateModel", "Equal", "Unequal"]))
            throw new InvalidDataException("Missing row predicate or model receiver: " + string.Join(", ", expected.Except(seen)));
    }
}
