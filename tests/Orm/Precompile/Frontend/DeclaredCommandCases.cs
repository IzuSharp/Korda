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
                    int Parts(OrmSession s, int a, int b) =>
                        Sql.Command({{factory}}, Input, SqlTemplatePart.From(field: Sql.Value(a)), SqlTemplatePart.From(Sql.Value(b))).Execute(s);
                    int Empty(OrmSession s) => Sql.Command(text: "DELETE FROM counters WHERE x=4", profile: {{factory}}).Execute(s);
                    int SingleNamed(OrmSession s, int a) => Sql.Command(profile: {{factory}}, text: "DELETE FROM counters WHERE x={0}",
                        parts: SqlTemplatePart.From(Sql.Value(a))).Execute(s);
                    int NamedRemainder(OrmSession s, int a, int b) => Sql.Command(profile: {{factory}}, text: Input,
                        firstBinding: Sql.Value(a), remainingBindings: Sql.Value(b)).Execute(s);
                    int Reordered(OrmSession s, int a, int b) =>
                        Sql.Command(remainingBindings: Sql.Value(b), firstBinding: Sql.Value(a),
                            text: Input, profile: {{factory}}).Execute(s);
                    int Mixed(OrmSession s, string label, long serial, double scale) =>
                        Sql.Command({{factory}}, "UPDATE counters SET x={2}, y={0} WHERE z={1} OR y={0}",
                            Sql.Value(label), Sql.Value(serial), Sql.Value(scale)).Execute(s);
                    int TypedParts(OrmSession s, decimal price, bool active) =>
                        Sql.Command({{factory}}, "UPDATE counters SET x={1} WHERE y={0}",
                            SqlTemplatePart.From(Sql.Value(price)), SqlTemplatePart.From(Sql.Value(active))).Execute(s);
                    int Raw(OrmSession s) => Sql.Raw(text: "UPDATE counters SET y='{9}?' WHERE x=0", profile: {{factory}}).AsCommand().Execute(s);
                    int Allowed(OrmSession s) => Sql.Raw({{factory}}, "DELETE FROM counters").AsCommand(allowAllRows: true).Execute(s);
                    int Composed(OrmSession s, int a) => Sql.Fragment(text: "UPDATE counters SET y={0}",
                        children: SqlTemplatePart.From(Sql.Value(a)), profile: {{factory}}).AsCommand(allowAllRows: true).Execute(s);
                    int ConditionPart(OrmSession s, int a, int b) => Sql.Command({{factory}}, "DELETE FROM counters WHERE {0}",
                        SqlTemplatePart.From(predicate: Sql.Value(a).Eq(Sql.Value(b)))).Execute(s);
                    int ComposedCondition(OrmSession s, int a, int b) => Sql.Fragment({{factory}}, "UPDATE counters SET y={1} WHERE {0}",
                        SqlTemplatePart.From(predicate: Sql.Value(a).Lt(Sql.Value(b))), SqlTemplatePart.From(Sql.Value(a))).AsCommand().Execute(s);
                    int Dynamic(OrmSession s, string sql, int a) => Sql.Command({{factory}}, sql, Sql.Value(a)).Execute(s);
                    int Invalid(OrmSession s, int a) => Sql.Command({{factory}}, "DELETE FROM counters", Sql.Value(a)).Execute(s);
                    int Opaque(OrmSession s, DeclaredSqlCommand command) => command.Execute(s);
                    int UnknownProfile(OrmSession s, SqlProfile profile, int a) =>
                        Sql.Command(profile, "DELETE FROM counters WHERE x={0}", Sql.Value(a)).Execute(s);
                    int Indirect(OrmSession s, int a, IField[] parts) =>
                        Sql.Command({{factory}}, Input, Sql.Value(a), parts).Execute(s);
                    int EscapedPart(OrmSession s, SqlTemplatePart part) =>
                        Sql.Command({{factory}}, "DELETE FROM counters WHERE x={0}", part).Execute(s);
                    int RawText(OrmSession s, string sql) => Sql.Raw({{factory}}, sql).AsCommand().Execute(s);
                    int AllRows(OrmSession s) => Sql.Raw({{factory}}, "DELETE FROM counters").AsCommand().Execute(s);
                    int NotDml(OrmSession s) => Sql.Raw({{factory}}, "SELECT 1").AsCommand().Execute(s);
                    int DynamicPolicy(OrmSession s, bool allow) => Sql.Raw({{factory}}, "DELETE FROM counters").AsCommand(allow).Execute(s);
                    int EscapedFragment(OrmSession s, SqlFragment fragment) => fragment.AsCommand().Execute(s);
                    int EscapedArray(OrmSession s, SqlTemplatePart[] parts) =>
                        Sql.Command({{factory}}, Input, parts).Execute(s);
                }
                """;
            var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DeclaredSites.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var catalog = MethodBindingCatalog.Core;
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 26 || !sites.Skip(14).Select(s => s.Diagnostic?.Code)
                .SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC003", "ORMPC004", "ORMPC003", "ORMPC003",
                    "ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC003", "ORMPC003"]))
                throw new Exception("Declared command classifications: " + string.Join(", ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
            var edits = new List<SiteReplacement>();
            var first = Sql.Value(11);
            var second = Sql.Value(22);
            var twoFields = Sql.Command(profile.Profile, statement, first, second);
            (DeclaredSqlCommand Command, int[] PhysicalOrder)[] expected = [
                (twoFields, [1, 0, 1]), (twoFields, [1, 0, 1]),
                (Sql.Command(profile.Profile, statement, SqlTemplatePart.From(first), SqlTemplatePart.From(second)), [1, 0, 1]),
                (Sql.Command(profile.Profile, "DELETE FROM counters WHERE x=4"), []),
                (Sql.Command(profile.Profile, "DELETE FROM counters WHERE x={0}", SqlTemplatePart.From(first)), [0]),
                (twoFields, [1, 0, 1]), (twoFields, [0, 1, 0]),
                (Sql.Command(profile.Profile, "UPDATE counters SET x={2}, y={0} WHERE z={1} OR y={0}",
                    Sql.Value("label"), Sql.Value(11L), Sql.Value(0.5d)), [2, 0, 1, 0]),
                (Sql.Command(profile.Profile, "UPDATE counters SET x={1} WHERE y={0}",
                    SqlTemplatePart.From(Sql.Value(1.5m)), SqlTemplatePart.From(Sql.Value(true))), [1, 0]),
                (Sql.Raw(profile.Profile, "UPDATE counters SET y='{9}?' WHERE x=0").AsCommand(), []),
                (Sql.Raw(profile.Profile, "DELETE FROM counters").AsCommand(allowAllRows: true), []),
                (Sql.Fragment(profile.Profile, "UPDATE counters SET y={0}", SqlTemplatePart.From(first)).AsCommand(allowAllRows: true), [0]),
                (Sql.Command(profile.Profile, "DELETE FROM counters WHERE {0}", SqlTemplatePart.From(first.Eq(second))), [0, 1]),
                (Sql.Fragment(profile.Profile, "UPDATE counters SET y={1} WHERE {0}", SqlTemplatePart.From(first.Lt(second)),
                    SqlTemplatePart.From(Sql.Value(11))).AsCommand(), [2, 0, 1])];
            foreach (var (site, e) in sites.Zip(expected))
            {
                var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
                var ordinary = SqlRenderer.Render(e.Command, profile.Profile);
                var template = plan.Variants.Single().Templates[profile.Name];
                if (template.Sql != ordinary.Sql || template.TemplateId != ordinary.Id || !template.RequiresZeroRowsets ||
                    template.SessionRequirement != ordinary.SessionRequirement || !template.AppliedRuleIds.SequenceEqual(ordinary.AppliedRuleIds) ||
                    !template.Parameters.Select(p => p.Type).SequenceEqual(ordinary.Parameters.Select(p => p.Type)) ||
                    plan.Captures.Length != e.PhysicalOrder.Distinct().Count() || !plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap
                        .Select(o => o.SourceId).SequenceEqual(e.PhysicalOrder))
                    throw new Exception("Declared SQL changed the parameter order or command contract on " + profile.Name);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
