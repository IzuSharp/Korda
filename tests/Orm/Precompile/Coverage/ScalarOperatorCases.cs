using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarOperatorCases
{
    private sealed record Case(string Group, string Method, string Symbol, string Operation, JsonElement Expected);

    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog, bool sqliteMath = false)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var cases = JsonSerializer.Deserialize<Case[]>(File.ReadAllBytes(Path.Combine(directory, "scalar-operators.json")), options)!;
        var profiles = MathProfileCases.Profiles(sqliteMath);
        var defaultSqlite = MathProfileCases.Profiles(false).Single(p => p.Profile.Family == DatabaseFamily.Sqlite);
        if (sqliteMath) MathProfileCases.WriteConfiguration(Path.Combine(directory, "korda-orm.profiles.json"));
        var symbols = catalog.Bindings.ToDictionary(row => row.DocumentationId);
        foreach (var group in cases.GroupBy(item => item.Group))
        {
            var path = Path.Combine(directory, group.Key + ".cs");
            var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
            var expected = group.ToDictionary(item => item.Method);
            if (sqliteMath)
            {
                var selected = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                    SqlPrecompilePolicy.Require, [defaultSqlite], catalog.Bindings, catalog.Matches, default);
                var disabled = selected.Where(site => site.Site.Policy == SqlPrecompilePolicy.Require).ToArray();
                if (disabled.Length != expected.Count || disabled.Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC009"))
                    throw new InvalidDataException(group.Key + " requires the explicit SQLite math capability.");
            }
            if (sites.Length != 2 * expected.Count || sites.Count(s => s.Site.Policy == SqlPrecompilePolicy.Off) != expected.Count)
                throw new InvalidDataException(group.Key + " needs matching ordinary and compiled scalar sites.");
            var edits = new List<SiteReplacement>();
            var model = compilation.GetSemanticModel(tree);
            foreach (var site in sites.Where(s => s.Site.Policy != SqlPrecompilePolicy.Off))
            {
                var syntax = tree.GetRoot().FindNode(site.Site.SourceSpan);
                var method = syntax.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
                var item = expected[method];
                var plan = site.Plan ?? throw new InvalidDataException($"{group.Key}.{method} {item.Symbol}: {site.Diagnostic}");
                bool matched = syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
                    .Select(i => model.GetSymbolInfo(i).Symbol).OfType<IMethodSymbol>()
                    .Select(m => (m.ReducedFrom ?? m).OriginalDefinition)
                    .Any(m => m.GetDocumentationCommentId() == item.Symbol && catalog.Matches(m, symbols[item.Symbol]));
                if (!matched || symbols[item.Symbol].OperationId != item.Operation)
                    throw new InvalidDataException($"{group.Key}.{method} does not use the declared scalar overload {item.Symbol}.");
                var templates = plan.Variants.Single().Templates;
                if (templates.Count != profiles.Length || profiles.Any(p => !templates.TryGetValue(p.Name, out var t) ||
                    t.Profile != p.Profile || t.Result?.Columns.Length != 1 || !t.Sql.StartsWith("SELECT ", StringComparison.Ordinal) ||
                    !t.Parameters.Select(x => x.Ordinal).SequenceEqual(Enumerable.Range(0, t.Parameters.Length))))
                    throw new InvalidDataException($"{item.Symbol} has an incomplete scalar projection or parameter layout.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var message))
                    throw new InvalidDataException($"{item.Symbol}: {message}");
                edits.Add(replacement);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
        const string modelOwner = "M:Korda.Orm.ScalarModelOperations.";
        var exercised = cases.Select(item => item.Symbol).ToHashSet(StringComparer.Ordinal);
        var models = symbols.Keys.Where(id => id.StartsWith(modelOwner, StringComparison.Ordinal));
        if (sqliteMath ? exercised.Count != 116 : exercised.Count != 1466 || models.Any(id => !exercised.Contains(id)))
            throw new InvalidDataException("The portable scalar or named QOM operand inventory changed.");
    }
}
