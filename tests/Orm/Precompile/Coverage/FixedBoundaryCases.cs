using System.Text;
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

internal static class FixedBoundaryCases
{
    internal static void Verify(CSharpCompilation basis, string corpus, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(corpus, "LockMergeDocumentBoundary.cs.txt");
        var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        foreach (var profile in new[] { PostgreSqlProfile.Create(), SqliteProfile.Create(), MySqlProfile.Create(0), MariaDbProfile.Create(0) })
        {
            bool pg = profile.Family == DatabaseFamily.PostgreSql, sqlite = profile.Family == DatabaseFamily.Sqlite,
                maria = profile.Family == DatabaseFamily.MariaDb;
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("required", profile, "fixture")], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 7) throw new InvalidDataException("Lost a lock, MERGE or JSON_TABLE boundary.");
            var replacements = new List<SiteReplacement>();
            foreach (var site in sites)
            {
                string name = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
                string? rejection = name switch
                {
                    "Alias" when sqlite => "lock.sqlite",
                    "Alias" when maria => "lock.of",
                    "Upsert" or "DeleteBeforeUpdate" or "RemoveAsync" when !pg => "merge",
                    "FixedWait" when sqlite => "lock.sqlite",
                    "FixedWait" when !maria => "lock.wait.multiple-statements",
                    "Json" when sqlite => "json-table.sqlite",
                    _ => null
                };
                if (name == "DynamicWait")
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC004" || !site.RejectedProfiles.IsEmpty)
                        throw new InvalidDataException("A runtime WAIT value requires a dynamic shape classification.");
                    continue;
                }
                if (rejection is not null)
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC009" ||
                        !site.RejectedProfiles.Any(r => r.Reason.Contains(rejection, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException($"{name} must report its fixed {profile.Family} rejection {rejection}: {site.Diagnostic?.Message}");
                    continue;
                }
                var plan = site.Plan ?? throw new InvalidDataException($"{name} on {profile.Family}: {site.Diagnostic?.Code} {site.Diagnostic?.Message}");
                var template = plan.Variants.Single().Templates.Single().Value;
                if (name == "Alias" && !template.Sql.EndsWith(pg ? "FOR UPDATE OF \"book_alias\" SKIP LOCKED" : "FOR UPDATE OF `book_alias` SKIP LOCKED", StringComparison.Ordinal))
                    throw new InvalidDataException("The OF target must name the local table alias: " + template.Sql);
                if (name is "Upsert" or "DeleteBeforeUpdate" or "RemoveAsync" && template.Result?.Columns is not [{ Alias: "Value1" }, { Alias: "Value2" }])
                    throw new InvalidDataException("The MERGE result lost a positional output column.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure)) throw new InvalidDataException(failure);
                replacements.Add(replacement);
            }
            try { RewriteVerifier.Apply(compilation, replacements); }
            catch (RebindException e) { throw new InvalidDataException(e.Diagnostic.ToString(), e); }
        }
    }
}
