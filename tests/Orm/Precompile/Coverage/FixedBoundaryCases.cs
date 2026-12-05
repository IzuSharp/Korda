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
        VerifyFrameTransport(basis, corpus, catalog);
        string path = Path.Combine(corpus, "LockMergeDocumentBoundary.cs.txt");
        var text = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        string settersPath = Path.Combine(corpus, "LockWaitSetters.cs.txt");
        var setters = CSharpSyntaxTree.ParseText(SourceText.From(File.ReadAllText(settersPath), Encoding.UTF8, SourceHashAlgorithm.Sha256), path: settersPath);
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree, setters);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        foreach (var profile in new[] { PostgreSqlProfile.Create(), SqliteProfile.Create(), MySqlProfile.Create(0), MariaDbProfile.Create(0) })
        {
            bool pg = profile.Family == DatabaseFamily.PostgreSql, sqlite = profile.Family == DatabaseFamily.Sqlite,
                maria = profile.Family == DatabaseFamily.MariaDb;
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("required", profile, "fixture")], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 7) throw new InvalidDataException("Lost a lock, MERGE or JSON_TABLE boundary.");
            var setterSites = FluentFrontend.Analyze(compilation, setters, settersPath, Convert.ToHexStringLower(setters.GetText().GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("required", profile, "fixture")], catalog.Bindings, catalog.Matches, default);
            if (setterSites.Length != 6) throw new InvalidDataException("Lost an ordinary or model lock-wait control.");
            var replacements = new List<SiteReplacement>();
            foreach (var site in sites.Concat(setterSites))
            {
                string name = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
                string? rejection = name switch
                {
                    "Alias" when sqlite => "lock.sqlite",
                    "Alias" when maria => "lock.of",
                    "Upsert" or "DeleteBeforeUpdate" or "RemoveAsync" when !pg => "merge",
                    "FixedWait" or "Explicit" or "Immediate" or "Replaced" or "Bounded" or "ReplacedBounded" or "NamedShare" when sqlite => "lock.sqlite",
                    "FixedWait" or "Bounded" when !maria => "lock.wait.multiple-statements",
                    "NamedShare" when maria => "lock.of",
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
                string? lockSql = name switch
                {
                    "Explicit" or "Immediate" => "FOR UPDATE NOWAIT",
                    "Replaced" or "ReplacedBounded" => "FOR UPDATE SKIP LOCKED",
                    "Bounded" => "FOR UPDATE WAIT 1",
                    "NamedShare" => pg ? "FOR SHARE OF \"local_rows\" NOWAIT" : "FOR SHARE OF `local_rows` NOWAIT",
                    _ => null
                };
                if (lockSql is not null && !template.Sql.EndsWith(lockSql, StringComparison.Ordinal))
                    throw new InvalidDataException($"{name} lost its final strength, target or wait policy: {template.Sql}");
                if (name is "Upsert" or "DeleteBeforeUpdate" or "RemoveAsync" && template.Result?.Columns is not [{ Alias: "Value1" }, { Alias: "Value2" }])
                    throw new InvalidDataException("The MERGE result lost a positional output column.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure)) throw new InvalidDataException(failure);
                replacements.Add(replacement);
            }
            try { RewriteVerifier.Apply(compilation, replacements); }
            catch (RebindException e) { throw new InvalidDataException(e.Diagnostic.ToString(), e); }
        }
    }

    private static void VerifyFrameTransport(CSharpCompilation basis, string corpus, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(corpus, "MariaDbFrameTransport.cs.txt");
        var source = File.ReadAllText(path);
        var (compilation, sites) = Analyze(source);
        var site = sites.Single();
        var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.Message);
        var template = plan.Variants.Single().Templates.Single().Value;
        if (template.Profile.Settings.GetValueOrDefault("command_transport") != "mysqlconnector.text" ||
            template.Parameters is not [{ Name: var name, Constraint: ParameterValueConstraint.NonNegativeInt64 }] ||
            !template.Sql.Contains($"ROWS BETWEEN @{name} PRECEDING AND CURRENT ROW", StringComparison.Ordinal))
            throw new InvalidDataException("A direct frame parameter lost the MariaDB text profile, slot or constraint: " + template.Sql);
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure))
            throw new InvalidDataException(failure);
        RewriteVerifier.Apply(compilation, [replacement]);

        var (_, dynamicSites) = Analyze(source.Replace("\"pcov_frame_books\"", "System.Environment.MachineName", StringComparison.Ordinal));
        var dynamicQuery = dynamicSites.Single(s => s.Site.Root is Microsoft.CodeAnalysis.Operations.IInvocationOperation { TargetMethod.Name: "ToList" });
        if (dynamicQuery.Plan is not null || dynamicQuery.Diagnostic?.Code != "ORMPC003")
            throw new InvalidDataException("A runtime table name entered a fixed explicit window plan.");

        (CSharpCompilation, System.Collections.Immutable.ImmutableArray<FrontendSite>) Analyze(string input)
        {
            var text = SourceText.From(input, Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var candidate = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
            var sites = FluentFrontend.Analyze(candidate, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("maria", MariaDbProfile.Create(0), "fixture")], catalog.Bindings, catalog.Matches, default);
            return (candidate, sites);
        }
    }
}
