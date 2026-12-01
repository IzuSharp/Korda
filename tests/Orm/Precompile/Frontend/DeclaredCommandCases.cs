using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class DeclaredCommandCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        foreach (var profile in profiles)
        {
            string factory = profile.Name switch
            {
                "lite" => "SqliteProfile.Create()", "pg" => "PostgreSqlProfile.Create()",
                "my" => "MySqlProfile.Create(0)", "ma" => "MariaDbProfile.Create(0)", _ => throw new ArgumentException()
            };
            const string statement = "INSERT INTO counters (x, y, z) VALUES ({1}, {0}, {1})";
            string code = $$"""
                using System.Threading;
                using System.Threading.Tasks;
                using Korda.Orm;
                using Korda.Orm.Execution;
                class DeclaredSites {
                    const string Input = "{{statement}}";
                    int Run(OrmSession s, int a, int b) =>
                        Sql.Command({{factory}}, Input, Sql.Value(a), Sql.Value(b)).Execute(s);
                    Task<int> Async(OrmSession s, int a, int b, CancellationToken ct) =>
                        MutationExecutionExtensions.ExecuteAsync(session: s, cancellationToken: ct,
                            command: Sql.Command({{factory}}, Input, Sql.Value(a), Sql.Value(b)));
                    int Reordered(OrmSession s, int a, int b) =>
                        Sql.Command(remainingBindings: Sql.Value(b), firstBinding: Sql.Value(a),
                            text: Input, profile: {{factory}}).Execute(s);
                    int Dynamic(OrmSession s, string sql, int a) => Sql.Command({{factory}}, sql, Sql.Value(a)).Execute(s);
                    int Invalid(OrmSession s, int a) => Sql.Command({{factory}}, "DELETE FROM counters", Sql.Value(a)).Execute(s);
                    int Opaque(OrmSession s, DeclaredSqlCommand command) => command.Execute(s);
                    int UnknownProfile(OrmSession s, SqlProfile profile, int a) =>
                        Sql.Command(profile, "DELETE FROM counters WHERE x={0}", Sql.Value(a)).Execute(s);
                    int Indirect(OrmSession s, int a, IField[] parts) =>
                        Sql.Command({{factory}}, Input, Sql.Value(a), parts).Execute(s);
                }
                """;
            var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DeclaredSites.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var catalog = MethodBindingCatalog.Core;
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 8 || !sites.Skip(3).Select(s => s.Diagnostic?.Code)
                .SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC003", "ORMPC004", "ORMPC003"]))
                throw new Exception("Declared command classifications: " + string.Join(", ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
            var edits = new List<SiteReplacement>();
            foreach (var (site, index) in sites.Take(3).Select((s, i) => (s, i)))
            {
                var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
                var ordinary = SqlRenderer.Render(Sql.Command(profile.Profile, statement, Sql.Value(11), Sql.Value(22)), profile.Profile);
                var template = plan.Variants.Single().Templates[profile.Name];
                if (template.Sql != ordinary.Sql || template.TemplateId != ordinary.Id || !template.RequiresZeroRowsets ||
                    template.SessionRequirement != ordinary.SessionRequirement || !template.AppliedRuleIds.SequenceEqual(ordinary.AppliedRuleIds) ||
                    plan.Captures.Length != 2 || !plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap
                        .Select(o => o.SourceId).SequenceEqual(index == 2 ? [0, 1, 0] : new[] {1, 0, 1}))
                    throw new Exception("Declared SQL changed the parameter order or command contract on " + profile.Name);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
