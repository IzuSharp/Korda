using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ScalarValueCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            #nullable enable
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App
            {
                long Wide(long x, OrmSession s) => Sql.Select(Sql.Value(x)).First(s);
                bool Flag(bool x, OrmSession s) => Sql.Select(Sql.Value(x)).First(s);
                string Text(string x, OrmSession s) => Sql.Select(Sql.Value(x)).First(s);
                double Approximate(double x, OrmSession s) => Sql.Select(Sql.Value(value: x, type: SqlTypes.Float64)).First(s);
                decimal Exact(decimal x, OrmSession s) => Sql.Select(Sql.Value<decimal>(x)).First(s);
                string Opaque(string x, SqlType<string> type, OrmSession s) => Sql.Select(Sql.Value(x, type)).First(s);
                string? Nullable(string? x, OrmSession s) => Sql.Select(Sql.Value(x, SqlTypes.NullableText)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Values.cs");
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 7 || sites[5] is not { Plan: null, Diagnostic.Code: "ORMPC012" })
            throw new InvalidOperationException("A scalar capture with an opaque descriptor must remain unproved.");
        Compare(sites[0], SqlTypes.Int64);
        Compare(sites[1], SqlTypes.Boolean);
        Compare(sites[2], SqlTypes.Text);
        Compare(sites[3], SqlTypes.Float64);
        Compare(sites[4], SqlTypes.Decimal);
        Compare(sites[6], SqlTypes.NullableText);

        VerifyFunctions(basis, profiles);

        void Compare<T>(FrontendSite site, SqlType<T> type)
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            var descriptor = plan.Captures.Single().Descriptor;
            if (descriptor != type.Descriptor || plan.EvaluationGroups.Single().Result.Slots.Single().Descriptor != descriptor)
                throw new InvalidOperationException("Scalar metadata changed between capture and token.");
            var query = Sql.Select(Sql.Value(Sql.Param("x", type)));
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(query, profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql || actual.Parameters.Single().Type != descriptor ||
                    actual.Result!.Columns.Single().Type != descriptor || !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds))
                    throw new InvalidOperationException($"A typed scalar differs on {profile.Name}.");
            }
        }
    }

    private static void VerifyFunctions(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        (string Name, int Arity, Query<string> Query)[] rows = [
            ("Upper", 1, Sql.Select(Sql.Upper(Sql.Value("aB")))),
            ("Lower", 1, Sql.Select(Sql.Lower(Sql.Value("aB")))),
            ("Ltrim", 1, Sql.Select(Sql.Ltrim(Sql.Value("  Ab  ")))),
            ("Rtrim", 1, Sql.Select(Sql.Rtrim(Sql.Value("  Ab  ")))),
            ("Trim", 1, Sql.Select(Sql.Trim(Sql.Value("  Ab  ")))),
            ("Ltrim", 2, Sql.Select(Sql.Ltrim(Sql.Value("xxabxx"), Sql.Value("x")))),
            ("Rtrim", 2, Sql.Select(Sql.Rtrim(Sql.Value("xxabxx"), Sql.Value("x")))),
            ("Trim", 2, Sql.Select(Sql.Trim(Sql.Value("xxabxx"), Sql.Value("x")))),
            ("Reverse", 1, Sql.Select(Sql.Reverse(Sql.Value("aλb")))),
            ("Concat", 2, Sql.Select(Sql.Concat(Sql.Value("O'Brien "), Sql.Value("λ")))),
            ("Replace", 2, Sql.Select(Sql.Replace(Sql.Value("abracadabra"), Sql.Value("a")))),
            ("Replace", 3, Sql.Select(Sql.Replace(Sql.Value("aa-bb"), Sql.Value("a"), Sql.Value("λ"))))
        ];
        var calls = rows.SelectMany(row => Enumerable.Range(0, 1 << row.Arity).Select(mask => (row, mask))).ToArray();
        var source = "using Korda.Orm; using Korda.Orm.Execution; class Functions {" + string.Join("\n",
            calls.Select((c, i) => $"string Q{i}(string value, OrmSession s) => Sql.Select(Sql.{c.row.Name}(" +
                string.Join(", ", Enumerable.Range(0, c.row.Arity).Select(p => (c.mask & (1 << p)) == 0 ?
                    "Sql.Value(value)" : "value")) + ")).First(s);")) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "TextFunctions.cs");
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != calls.Length) throw new InvalidOperationException("Missing text function site.");
        foreach (var (site, (row, mask)) in sites.Zip(calls))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            var group = plan.EvaluationGroups.Single(g => g.ParentGroupId == null);
            var raw = Enumerable.Range(0, row.Arity).Where(p => (mask & (1 << p)) != 0).ToArray();
            if (!group.PostInputStepOrdinals.Select(step => plan.Captures.Single(c => c.EvaluationStepOrdinal == step).ParameterOrdinal)
                    .SequenceEqual(raw) ||
                !group.Result.Slots.Select(slot => slot.ResultOrdinal).SequenceEqual(Enumerable.Range(0, raw.Length)))
                throw new InvalidOperationException($"Incorrect body snapshots for {row.Name}/{mask}.");
            foreach (var layout in plan.BindingBoundaries.Single().Layouts.Values)
                foreach (var occurrence in layout.OccurrenceTokenMap)
                    if (occurrence.ResultTokenOrdinal != plan.Captures[occurrence.SourceId].ResultOrdinal)
                        throw new InvalidOperationException("The renderer occurrence lost its capture's group result ordinal.");
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(row.Query, profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                if (actual.TemplateId != expected.Id || actual.Sql != expected.Sql ||
                    !actual.Parameters.Select(p => p.Type).SequenceEqual(expected.Parameters.Select(p => p.Type)) ||
                    !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds))
                    throw new InvalidOperationException($"A text function differs on {profile.Name}: {row.Name}/{row.Arity}.");
            }
        }
    }

}
