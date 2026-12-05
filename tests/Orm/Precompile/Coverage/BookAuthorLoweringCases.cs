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

internal static class BookAuthorLoweringCases
{
    internal static void Verify(CSharpCompilation basis, string corpus, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(corpus, "BookAuthorLowerings.cs.txt");
        var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        foreach (var profile in new[] { PostgreSqlProfile.Create(), SqliteProfile.Create(), MySqlProfile.Create(0), MariaDbProfile.Create(0) })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("profile", profile, "fixture")], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 12) throw new InvalidDataException("Missing Book/Author lowering sites.");
            var stable = Sql.One().As("n");
            var ordinary = SqlRenderer.Render(Sql.Select(stable).Qualify(stable.Gt(Sql.Literal(0))), profile);
            var draw = Sql.Rand().As("draw");
            try
            {
                SqlRenderer.Render(Sql.Select(draw).Qualify(draw.Gt(Sql.Literal(0.5d))), profile);
                throw new InvalidDataException("QUALIFY accepted a volatile projection alias.");
            }
            catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "qualify.unsafe-alias") { }
            var failures = new List<string>();
            var replacements = new List<SiteReplacement>();
            foreach (var site in sites)
            {
                var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
                if (method is "ReassignedQualifyAlias" or "ComputedQualifyAlias")
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC004" || !site.RejectedProfiles.IsEmpty)
                        failures.Add($"{method} admitted a changing field declaration: {site.Diagnostic}");
                    continue;
                }
                string? refusal = method switch
                {
                    "VolatileSort" when profile.Family != DatabaseFamily.PostgreSql => "distinct-on.unsafe-ordering",
                    "VolatileQualifyAlias" => "qualify.unsafe-alias",
                    _ => null
                };
                if (refusal != null)
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC009" ||
                        !site.RejectedProfiles.Any(p => p.Reason == refusal))
                        failures.Add($"{method}: {site.Diagnostic}");
                    continue;
                }
                if (site.Plan is not { } plan)
                {
                    var diagnostic = site.Diagnostic!;
                    failures.Add($"{method}: {diagnostic.Message} at {diagnostic.Source?.StartLine}:{diagnostic.Source?.StartColumn}");
                    continue;
                }
                var template = plan.Variants.Single().Templates.Values.Single();
                bool mysqlFamily = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
                bool valid = method switch
                {
                    "Distinguished" => plan.ResultShape?.Columns.Length == 2 &&
                        template.Result?.Columns.Length == 2 &&
                        template.AppliedRuleIds.Contains("distinct-on.row-number") == (profile.Family != DatabaseFamily.PostgreSql),
                    "Qualified" or "QualifiedTail" => template.AppliedRuleIds.Contains("qualify.window-filter"),
                    "StableQualifyAlias" => template.Sql == ordinary.Sql && template.TemplateId == ordinary.Id &&
                        template.Result?.Columns.Length == 1 && template.Result.Columns[0].Alias == "n",
                    "FilteredCount" or "FilteredSum" => template.Parameters.Length == 1 &&
                        template.Sql.Contains("FILTER", StringComparison.OrdinalIgnoreCase) == !mysqlFamily &&
                        (!mysqlFamily || template.Sql.Contains("CASE", StringComparison.OrdinalIgnoreCase)),
                    "SemiJoined" or "AntiJoined" => template.Sql.Contains("EXISTS", StringComparison.OrdinalIgnoreCase),
                    _ => true
                };
                if (!valid) failures.Add($"{method}: {template.Sql}");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure))
                    failures.Add($"{method}: {failure}");
                else replacements.Add(replacement);
            }
            if (failures.Count != 0) throw new InvalidDataException(profile.Family + ": " + string.Join("\n", failures));
            RewriteVerifier.Apply(compilation, replacements);
        }
    }
}
