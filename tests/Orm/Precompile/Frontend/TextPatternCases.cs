using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class TextPatternCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Condition Predicate)>();
        void Add(Condition condition, [CallerArgumentExpression(nameof(condition))] string source = "") => cases.Add((source, condition));
        Add(PatternPredicates.Contains(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.Contains(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.ContainsIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.ContainsIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.EndsWith(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.EndsWith(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.EndsWithIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.EndsWithIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.EqualIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.EqualIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.Escape(PatternPredicates.Like(Sql.Value("abc", SqlTypes.Text), "a%"), '!'));
        Add(PatternPredicates.Like(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.Like(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(TextFields.Like(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text), '!'));
        Add(TextFields.Like(Sql.Value("abc", SqlTypes.Text), "a%", '!'));
        Add(TextFields.LikeNullable(Sql.Value<string?>("abc"), Sql.Value<string?>("a%"), '!'));
        Add(TextFields.LikeNullable(Sql.Value<string?>("abc"), "a%", '!'));
        Add(PatternPredicates.LikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.LikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text), '!'));
        Add(PatternPredicates.LikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.LikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%", '!'));
        Add(PatternPredicates.LikeRegex(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.LikeRegex(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotContains(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotContains(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotContainsIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotContainsIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotEqualIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotEqualIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotLike(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotLike(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(TextFields.NotLike(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text), '!'));
        Add(TextFields.NotLike(Sql.Value("abc", SqlTypes.Text), "a%", '!'));
        Add(TextFields.NotLikeNullable(Sql.Value<string?>("abc"), Sql.Value<string?>("a%"), '!'));
        Add(TextFields.NotLikeNullable(Sql.Value<string?>("abc"), "a%", '!'));
        Add(PatternPredicates.NotLikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotLikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text), '!'));
        Add(PatternPredicates.NotLikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotLikeIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%", '!'));
        Add(PatternPredicates.NotLikeRegex(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotLikeRegex(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotSimilarTo(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.NotSimilarTo(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text), '!'));
        Add(PatternPredicates.NotSimilarTo(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.NotSimilarTo(Sql.Value("abc", SqlTypes.Text), "a%", '!'));
        Add(PatternPredicates.SimilarTo(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.SimilarTo(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text), '!'));
        Add(PatternPredicates.SimilarTo(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.SimilarTo(Sql.Value("abc", SqlTypes.Text), "a%", '!'));
        Add(PatternPredicates.StartsWith(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.StartsWith(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.StartsWithIgnoreCase(Sql.Value("abc", SqlTypes.Text), Sql.Value("a%", SqlTypes.Text)));
        Add(PatternPredicates.StartsWithIgnoreCase(Sql.Value("abc", SqlTypes.Text), "a%"));
        Add(PatternPredicates.Contains(Sql.Value<string>("abc"), "a"));
        Add(Sql.Value("abc", SqlTypes.Text).Like(Sql.Any(Sql.Select(Sql.Value("a%", SqlTypes.Text)))));
        Add(Sql.Value("abc", SqlTypes.Text).NotLike(Sql.All(Sql.Select(Sql.Value("a%", SqlTypes.Text)).Where(Sql.False()))));
        Add(Sql.Value("abc", SqlTypes.Text).SimilarTo(Sql.Any(Sql.Select(Sql.Value("a%", SqlTypes.Text)))));
        Add(Sql.Value("abc", SqlTypes.Text).NotSimilarTo(Sql.All(Sql.Select(Sql.Value("a%", SqlTypes.Text)))));
        Add(Sql.Value("abc", SqlTypes.Text).Like("a%").WithPattern(Sql.Value("b%", SqlTypes.Text)));
        Add(Sql.Value("abc", SqlTypes.Text).Like("a%").WithPatternValue(Sql.Value("b", SqlTypes.Text)));
        Add(Sql.Value("a_b", SqlTypes.Text).Like("a!_%").WithPatternEscape('!'));
        Add(Sql.Value("a_b", SqlTypes.Text).Like("a!_%", '!').WithPatternEscape(null));
        Add(Sql.Value("x", SqlTypes.Text).Contains("y").GetPatternValue().AsField(SqlTypes.Text).Like("x"));
        Add(Sql.Value("x", SqlTypes.Text).Contains("y").GetPattern().AsField(SqlTypes.Text).Like("y"));
        Add(Sql.Value("a_b", SqlTypes.Text).Like(Sql.Escape(Sql.Value("a_b", SqlTypes.Text), '!'), '!'));
        Add(Sql.Value("a_b", SqlTypes.Text).Like(Sql.Literal(Sql.Escape("a_b", '!'), SqlTypes.Text), '!'));
        const string invalid = """
            object Invalid(char escape, OrmSession session) => Sql.Select(Sql.Field(Sql.Value("x", SqlTypes.Text).Like("x", escape))).First(session);
            object Wrong(OrmSession session) => Sql.Select(Sql.Field(Sql.True().Escape('!'))).First(session);
            """;
        string expanded = "object Wide(OrmSession s) => Sql.Select(Sql.Literal(Sql.Escape(\"" +
            new string('_', 300) + "\", '!'), SqlTypes.Text)).First(s);";
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" +
            string.Join("\n", cases.Select((x, i) => $"object Q{i}(OrmSession s) => Sql.Select(Sql.Field({x.Source})).First(s);")) + invalid + expanded + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "Patterns.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default, maxSqlBytes: 512);
        if (sites.Length != cases.Count + 3 || sites[^3].Diagnostic?.Code != "ORMPC004" ||
            sites[^2].Diagnostic?.Code != "ORMPC008" || sites[^1].Diagnostic?.Code != "ORMPC010")
            throw new InvalidOperationException("Unexpected structural escape diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        foreach (var (site, sample) in sites.Zip(cases))
        {
            foreach (var profile in profiles)
            {
                try
                {
                    var ordinary = SqlRenderer.Render(Sql.Select(Sql.Field(sample.Predicate)), profile.Profile);
                    var frozen = site.Plan?.Variants.Single().Templates.GetValueOrDefault(profile.Name);
                    if (frozen is null || frozen.Sql != ordinary.Sql || frozen.TemplateId != ordinary.Id ||
                        !frozen.Parameters.Select(p => p.Type).SequenceEqual(ordinary.Parameters.Select(p => p.Type)))
                        throw new InvalidOperationException(profile.Name + ": " + sample.Source + " " + site.Diagnostic?.Message);
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                {
                    if (!site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException("Expected profile rejection: " + sample.Source + " " + profile.Name);
                }
            }
        }
    }
}
