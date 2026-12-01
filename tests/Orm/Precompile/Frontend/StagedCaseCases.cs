using System.Collections.Immutable;
using System.Text;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class StagedCaseCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, (string Sql, string Id, SqlTypeDescriptor[] Parameters)> Render)>();
        void Add<T>(Field<T> field, [CallerArgumentExpression(nameof(field))] string source = "") => cases.Add((source, profile =>
        {
            var rendered = SqlRenderer.Render(Sql.Select(field), profile);
            return (rendered.Sql, rendered.Id.ToString(), rendered.Parameters.Select(p => p.Type).ToArray());
        }));
        Add(Sql.Case().When(Sql.True(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Case<int>(SqlTypes.Int32).When(Sql.True(), Sql.One()).Else(Sql.One()));
        Add(Sql.Case<int>(3, SqlTypes.Int32).When(Sql.One(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Case<int>(Sql.One()).When(Sql.One(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Case<int, int>(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()).Else(Sql.One()));
        Add(Sql.Choose().When(Sql.True(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Choose<int>(3, SqlTypes.Int32).When(Sql.One(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Choose<int>(Sql.One()).When(Sql.One(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Decode().When(Sql.True(), Sql.One()).Else(Sql.Zero()));
        Add(CaseOperations.Else<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), 3));
        Add(CaseOperations.Else<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.One()));
        Add(CaseOperations.Else<int>(Sql.Case(SqlTypes.NullableInt32).When(Sql.True(), Sql.Value((int?)8)), Sql.Select(Sql.One())));
        Add(CaseOperations.ElseReference<string>(Sql.Case(SqlTypes.NullableText).When(Sql.True(), Sql.Value<string?>("s")), Sql.Select(Sql.Value("s", SqlTypes.Text))));
        Add(CaseOperations.Else<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()), 3));
        Add(CaseOperations.Else<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()), Sql.One()));
        Add(CaseOperations.End<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One())));
        Add(CaseOperations.End<int>(Sql.Case(SqlTypes.NullableInt32).When(Sql.True(), Sql.Value((int?)8))));
        Add(CaseOperations.EndReference<string>(Sql.Case(SqlTypes.Text).When(Sql.True(), Sql.Value("s", SqlTypes.Text))));
        Add(CaseOperations.End<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One())));
        Add(CaseOperations.End<int, int>(Sql.Case(Sql.One(), SqlTypes.NullableInt32).When(Sql.One(), Sql.Value((int?)8))));
        Add(CaseOperations.EndReference<int, string>(Sql.Case(Sql.One(), SqlTypes.Text).When(Sql.One(), Sql.Value("s", SqlTypes.Text))));
        Add(Sql.Case().Value<int>(3, SqlTypes.Int32).When(Sql.One(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.Case().Value<int>(Sql.One()).When(Sql.One(), Sql.One()).Else(Sql.Zero()));
        Add(Sql.When<int>(Sql.True(), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.When<int>(Sql.True(), Sql.One()).Else(Sql.One()));
        Add(Sql.When<int>(Sql.True(), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.When<int>(Sql.Value(true), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.When<int>(Sql.Value(true), Sql.One()).Else(Sql.One()));
        Add(Sql.When<int>(Sql.Value(true), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.When<int>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.When<int>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.One()).Else(Sql.One()));
        Add(Sql.When<int>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.WhenReference<string>(Sql.True(), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(Sql.Case(Sql.One()).When<int>(3, 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.Case(Sql.One()).When<int>(3, Sql.One()).Else(Sql.One()));
        Add(Sql.Case(Sql.One()).When<int>(3, Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.Case(Sql.One()).When<int>(Sql.One(), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.Case(Sql.One()).When<int>(Sql.One(), Sql.One()).Else(Sql.One()));
        Add(Sql.Case(Sql.One()).When<int>(Sql.One(), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.Case(Sql.One()).WhenReference<string>(3, Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(Sql.Case(Sql.One()).WhenReference<string>(Sql.One(), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.True(), 3).Else(Sql.One()));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.True(), Sql.One()).Else(Sql.One()));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.Value(true), 3).Else(Sql.One()));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.Value(true), Sql.One()).Else(Sql.One()));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.Value((bool?)true, SqlTypes.NullableBoolean), 3).Else(Sql.One()));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()), Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.One()).Else(Sql.One()));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.NullableInt32).When(Sql.True(), Sql.Value((int?)8)), Sql.True(), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.NullableInt32).When(Sql.True(), Sql.Value((int?)8)), Sql.Value(true), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(CaseOperations.When<int>(Sql.Case(SqlTypes.NullableInt32).When(Sql.True(), Sql.Value((int?)8)), Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(CaseOperations.WhenReference<string>(Sql.Case(SqlTypes.NullableText).When(Sql.True(), Sql.Value<string?>("s")), Sql.True(), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(CaseOperations.WhenReference<string>(Sql.Case(SqlTypes.NullableText).When(Sql.True(), Sql.Value<string?>("s")), Sql.Value(true), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(CaseOperations.WhenReference<string>(Sql.Case(SqlTypes.NullableText).When(Sql.True(), Sql.Value<string?>("s")), Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(CaseOperations.When<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()), 3, 3).Else(Sql.One()));
        Add(CaseOperations.When<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()), 3, Sql.One()).Else(Sql.One()));
        Add(CaseOperations.When<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()), Sql.One(), 3).Else(Sql.One()));
        Add(CaseOperations.When<int, int>(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.One()), Sql.One(), Sql.One()).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.True(), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.True(), Sql.One()).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.True(), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.Case().When<int>(Sql.Value(true), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.Value(true), Sql.One()).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.Value(true), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.Case().When<int>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), 3, SqlTypes.Int32).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.One()).Else(Sql.One()));
        Add(Sql.Case().When<int>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.Select(Sql.One())).Else(Sql.Value((int?)8)));
        Add(Sql.Case().WhenReference<string>(Sql.True(), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(Sql.Case().WhenReference<string>(Sql.Value(true), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));
        Add(Sql.Case().WhenReference<string>(Sql.Value((bool?)true, SqlTypes.NullableBoolean), Sql.Select(Sql.Value("s", SqlTypes.Text))).Else(Sql.Value<string?>("fallback")));

        var methods = cases.Select((test,i) => $"object Q{i}(OrmSession s) => Sql.Select({test.Source}).First(s);");
        const string negatives = """
            object NoBranch(OrmSession s) => Sql.Select(Sql.Case(SqlTypes.Int32).End()).First(s);
            object Unproved(OrmSession s, SqlType<int> type) => Sql.Select(Sql.Case(type).When(Sql.True(), 3).Else(5)).First(s);
            """;
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" +
            string.Join("\n", methods) + negatives + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "StagedCases.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count + 2 || sites[^2].Diagnostic?.Code != "ORMPC008" || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidOperationException("Unexpected staged CASE diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        foreach (var (site, test) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(test.Source + ": " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var templates = plan.Variants.Single().Templates;
                try
                {
                    var expected = test.Render(profile.Profile);
                    if (!templates.TryGetValue(profile.Name, out var frozen) || expected.Sql != frozen.Sql ||
                        expected.Id != frozen.TemplateId.ToString() || !expected.Parameters.SequenceEqual(frozen.Parameters.Select(p => p.Type)))
                        throw new InvalidOperationException("Conditional function template differs for " + profile.Name + ": " + test.Source);
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                {
                    if (templates.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException("Unavailable conditional was admitted for " + profile.Name);
                }
            }
        }
    }
}
