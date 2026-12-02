using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class QuantifiedTruthCases
{
    internal static void Verify(CSharpCompilation basis, string corpus, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(corpus, "QuantifiedTruth.cs.txt");
        var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        foreach (var profile in new[] { PostgreSqlProfile.Create(), SqliteProfile.Create(), MySqlProfile.Create(0), MariaDbProfile.Create(0) })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("profile", profile, "fixture")], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 20) throw new InvalidDataException("Missing scalar, row or correlation contexts.");
            var failures = new List<string>();
            var replacements = new List<SiteReplacement>();
            foreach (var site in sites)
            {
                var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
                if (profile.Family == DatabaseFamily.MariaDb && method.EndsWith("Complex", StringComparison.Ordinal))
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC009" ||
                        !site.RejectedProfiles.Any(p => p.Reason == "quantifier.correlated-derived"))
                        failures.Add($"{method}: {site.Diagnostic}");
                    continue;
                }
                if (site.Plan is not { } plan) { failures.Add($"{method}: {site.Diagnostic?.Message}"); continue; }
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure))
                    failures.Add($"{method}: {failure}");
                else replacements.Add(replacement);
            }
            if (failures.Count != 0) throw new InvalidDataException(profile.Family + ": " + string.Join("\n", failures));
            RewriteVerifier.Apply(compilation, replacements);
        }
    }
}
