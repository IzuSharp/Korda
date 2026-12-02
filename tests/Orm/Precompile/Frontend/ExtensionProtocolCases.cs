using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ExtensionProtocolCases
{
    private const string RawCosh = "M:Korda.Orm.Sql.Cosh(System.Double)";
    private const string Exists = "M:Korda.Orm.Sql.Exists``1(Korda.Orm.Query{``0})";

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var text = SourceText.From("""
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App {
                int Unrelated(OrmSession s) => Sql.Select(Sql.One()).First(s);
                double? Raw(OrmSession s, double a) => Sql.Select(Sql.Cosh(a)).First(s);
                double? Field(OrmSession s, double a) => Sql.Select(Sql.Cosh(Sql.Value(a))).First(s);
                double? NullableRaw(OrmSession s, double? a) => Sql.Select(Sql.CoshNullable(a)).First(s);
                double? NullableField(OrmSession s, double? a) => Sql.Select(Sql.CoshNullable(Sql.Value(a))).First(s);
                int Nested(OrmSession s, int a) => Sql.Select(Sql.One()).Where(Sql.Exists(
                    Sql.Select(Sql.One()).Where(Sql.Exists(Sql.Select(Sql.One()).Where(Sql.Value(a).Gt(Sql.Zero())))))).FirstOrDefault(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ExtensionProtocol.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidOperationException(string.Join(Environment.NewLine, errors));
        var catalog = MethodBindingCatalog.Core;
        profiles = [.. profiles.Select(candidate => candidate.Profile.Family == DatabaseFamily.Sqlite
            ? candidate with { Profile = candidate.Profile with
                { Settings = candidate.Profile.Settings.SetItem("sqlite.enable_math_functions", "1") } }
            : candidate)];
        var original = catalog.Bindings.Where(binding => binding.OperationId != "scalar.cosh" &&
            binding.DocumentationId != Exists).ToImmutableArray();
        var raw = catalog.Bindings.Single(binding => binding.DocumentationId == RawCosh);
        var allOverloads = catalog.Bindings.Where(binding => binding.OperationId == "scalar.cosh").ToArray();
        if (allOverloads.Length != 4) throw new InvalidOperationException("The four exact COSH overloads changed.");
        var extended = original.AddRange(allOverloads);
        var complete = extended.Add(catalog.Bindings.Single(binding => binding.DocumentationId == Exists));

        var before = Analyze(original, 1);
        var oneOverload = Analyze(original.Add(raw), 2);
        var scalar = Analyze(extended, 5);
        var grammar = Analyze(complete, 6);
        foreach (var candidate in profiles)
        {
            string name = candidate.Name;
            var profile = candidate.Profile;
            var existing = Template(before[0]);
            if (Template(oneOverload[0]) != existing || Template(scalar[0]) != existing || Template(grammar[0]) != existing ||
                Template(oneOverload[1]) != Template(scalar[1]) || Template(scalar[1]) != Template(grammar[1]))
                throw new InvalidOperationException("Adding a new binding changed an already admitted template on " + name);
            var rawQuery = Sql.Select(Sql.Cosh(0D));
            var fieldQuery = Sql.Select(Sql.Cosh(Sql.Value(0D)));
            var nullable = Sql.Select(Sql.CoshNullable((double?)null));
            var nullableField = Sql.Select(Sql.CoshNullable(Sql.Value((double?)null)));
            var nested = Sql.Select(Sql.One()).Where(Sql.Exists(Sql.Select(Sql.One()).Where(
                Sql.Exists(Sql.Select(Sql.One()).Where(Sql.Value(7).Gt(Sql.Zero()))))));
            if (SqlRenderer.Render(nested, profile).Sql.Split("EXISTS (", StringSplitOptions.None).Length != 3)
                throw new InvalidOperationException("Both nested levels must use the shared EXISTS grammar.");
            Equal(1, rawQuery); Equal(2, fieldQuery); Equal(3, nullable); Equal(4, nullableField); Equal(5, nested);

            (TemplateId, string) Template(FrontendSite site)
            {
                var plan = site.Plan!.Variants.Single().Templates[name];
                return (plan.TemplateId, plan.Sql);
            }
            void Equal<T>(int index, Query<T> query)
            {
                var ordinary = SqlRenderer.Render(query, profile);
                var plan = grammar[index].Plan!.Variants.Single().Templates[name];
                if (ordinary.Id != plan.TemplateId || ordinary.Sql != plan.Sql ||
                    !ordinary.Parameters.Select(p => p.Type).SequenceEqual(plan.Parameters.Select(p => p.Type)))
                    throw new InvalidOperationException("Ordinary and compiled extension differ at " + index + " for " + name);
            }
        }

        ImmutableArray<FrontendSite> Analyze(ImmutableArray<MethodBinding> bindings, int accepted)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
                profiles, bindings, catalog.Matches, default);
            if (sites.Length != 6 || sites.Take(accepted).Any(site => site.Plan is null) ||
                sites.Skip(accepted).Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC002"))
                throw new InvalidOperationException($"Expected {accepted} admitted sites, got " +
                    string.Join(", ", sites.Select(s => s.Plan is not null ? "compiled" : s.Diagnostic?.Code)));
            return sites;
        }
    }
}
