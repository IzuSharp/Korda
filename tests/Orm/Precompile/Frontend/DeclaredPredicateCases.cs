using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class DeclaredPredicateCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        foreach (var candidate in profiles)
        {
            var profile = candidate.Profile;
            string factory = profile.Family switch
            {
                DatabaseFamily.Sqlite => "SqliteProfile.Create()", DatabaseFamily.PostgreSql => "PostgreSqlProfile.Create()",
                DatabaseFamily.MySql => "MySqlProfile.Create(0)", DatabaseFamily.MariaDb => "MariaDbProfile.Create(0)",
                _ => throw new InvalidOperationException()
            };
            var parts = new[] { SqlTemplatePart.From(Sql.Value(5)), SqlTemplatePart.From(Sql.Value(8)) };
            const string text = "{1} > {0} AND {1} > 0";
            const string children = "SqlTemplatePart.From(Sql.Value(5)), SqlTemplatePart.From(Sql.Value(8))";
            string inputs = $"{factory}, \"{text}\", {children}";
            var fragment = Sql.Fragment(profile, text, parts);
            var scalar = Sql.Condition((bool?)null);
            const string left = "Sql.Condition((bool?)null)";
            (string Source, Condition Value)[] cases = [
                ($"Sql.Fragment({inputs}).AsCondition()", fragment.AsCondition()),
                ($"{left}.And(Sql.Fragment({inputs}))", scalar.And(fragment)),
                ($"{left}.Or(Sql.Fragment({inputs}))", scalar.Or(fragment)),
                ($"{left}.Xor(Sql.Fragment({inputs}))", scalar.Xor(fragment)),
                ($"{left}.And({inputs})", scalar.And(profile, text, parts)),
                ($"{left}.Or({inputs})", scalar.Or(profile, text, parts)),
                ($"{left}.Xor({inputs})", scalar.Xor(profile, text, parts)),
                ($"Sql.True().And({factory}, \"1=1\")", Sql.True().And(profile, "1=1"))
            ];
            var methods = cases.Select((c, i) => $"bool? Q{i}(OrmSession s) => Sql.Select(Sql.Field({c.Source})).First(s);");
            string rest = $$"""
                bool? Dynamic(OrmSession s, string text) => Sql.Select(Sql.Field(Sql.False().Or({{factory}}, text))).First(s);
                bool? Bad(OrmSession s) => Sql.Select(Sql.Field(Sql.Fragment({{factory}}, "{1}=1").AsCondition())).First(s);
                bool? Unknown(OrmSession s, SqlProfile p) => Sql.Select(Sql.Field(Sql.False().Or(p, "1=1"))).First(s);
                """;
            var code = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" + string.Join("\n", methods) + rest + "}",
                Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(code, path: "Fragment" + candidate.Name + ".cs");
            var compilation = basis.AddSyntaxTrees(tree);
            if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new Exception(error.ToString());
            var catalog = MethodBindingCatalog.Core;
            var analyzed = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(code.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (analyzed.Length != cases.Length + 3 || !analyzed.Skip(cases.Length).Select(s => s.Diagnostic?.Code)
                .SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC004"]))
                throw new Exception("Unexpected declared predicate diagnostics: " + string.Join(",", analyzed.Select(s => s.Diagnostic?.Code)));
            foreach (var (actual, expected) in analyzed.Zip(cases))
            {
                var plan = actual.Plan ?? throw new Exception(expected.Source + ": " + actual.Diagnostic?.Message);
                var ordinary = SqlRenderer.Render(Sql.Select(Sql.Field(expected.Value)), profile);
                var variant = plan.Variants.Single();
                var result = variant.Templates[candidate.Name];
                if (variant.Templates.Count != 1 || actual.RejectedProfiles.Length != profiles.Length - 1 ||
                    result.TemplateId != ordinary.Id || result.Sql != ordinary.Sql ||
                    !ordinary.Parameters.Select(p => p.Type).SequenceEqual(result.Parameters.Select(p => p.Type)))
                    throw new Exception("Fragment profile, SQL, occurrence order or descriptor differs: " + expected.Source);
            }
        }
    }
}
