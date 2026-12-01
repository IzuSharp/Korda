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

internal static class ConditionalFunctionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, (string Sql, string Id, SqlTypeDescriptor[] Parameters)> Render)>();
        void Add<T>(Field<T> field, [CallerArgumentExpression(nameof(field))] string source = "") => cases.Add((source, profile =>
        {
            var rendered = SqlRenderer.Render(Sql.Select(field), profile);
            return (rendered.Sql, rendered.Id.ToString(), rendered.Parameters.Select(p => p.Type).ToArray());
        }));
        Add(Sql.If<int>(Sql.Unknown(), 3, 3, SqlTypes.Int32));
        Add(Sql.If<int>(Sql.Unknown(), 3, Sql.Value(3)));
        Add(Sql.If<int>(Sql.Unknown(), Sql.Value(3), 3));
        Add(Sql.If<int>(Sql.Unknown(), Sql.Value(3), Sql.Value(3)));
        Add(Sql.IfNull<int>(3, 3, SqlTypes.Int32));
        Add(Sql.IfNull<int>(3, Sql.Value(3)));
        Add(Sql.IfNull<int>(Sql.Value(3), 3));
        Add(Sql.IfNull<int>(Sql.Value(3), Sql.Value(3)));
        Add(Sql.Iif<int>(Sql.Unknown(), 3, 3, SqlTypes.Int32));
        Add(Sql.Iif<int>(Sql.Unknown(), 3, Sql.Value(3)));
        Add(Sql.Iif<int>(Sql.Unknown(), Sql.Value(3), 3));
        Add(Sql.Iif<int>(Sql.Unknown(), Sql.Value(3), Sql.Value(3)));
        Add(Sql.IsNull<int>(3, 3, SqlTypes.Int32));
        Add(Sql.IsNull<int>(3, Sql.Value(3)));
        Add(Sql.IsNull<int>(Sql.Value(3), 3));
        Add(Sql.IsNull<int>(Sql.Value(3), Sql.Value(3)));
        Add(FieldOperations.NullIf<int>(Sql.Value(3), 3));
        Add(FieldOperations.NullIf<int>(Sql.Value(3), Sql.Value(3)));
        Add(FieldOperations.NullIf<int>(Sql.Value((int?)3), Sql.Value((int?)3)));
        Add(FieldOperations.NullIf<int>(Sql.Value((int?)3), (int?)3));
        Add(FieldOperations.NullIfReference<string?>(Sql.Value<string?>("s"), "s"));
        Add(FieldOperations.NullIfReference<string?>(Sql.Value<string?>("s"), Sql.Value<string?>("s")));
        Add(Sql.NullIf<int>(3, 3));
        Add(Sql.NullIf<int>(3, Sql.Value(3)));
        Add(Sql.NullIfReference<string?>("s", "s"));
        Add(Sql.NullIfReference<string?>("s", Sql.Value<string?>("s")));
        Add(Sql.Nvl<int>(3, 3, SqlTypes.Int32));
        Add(Sql.Nvl<int>(3, Sql.Value(3)));
        Add(Sql.Nvl<int>(Sql.Value(3), 3));
        Add(Sql.Nvl<int>(Sql.Value(3), Sql.Value(3)));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), 3, 3, SqlTypes.Int32));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), 3, Sql.Value(3)));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), Sql.Value(3), 3));
        Add(Sql.Nvl2<int, int>(Sql.Value(3), Sql.Value(3), Sql.Value(3)));
        Add(Sql.Nvl(Sql.Value<string>("s"), Sql.Value("t", SqlTypes.Text)));
        Add(Sql.If(Sql.True(), Sql.Value<string?>("s"), Sql.Value<string?>("t")));
        Add(Sql.Nvl2(Sql.Literal(false), Sql.Value(1L), 11L));
        Add(Sql.IfNull(Sql.Value(3m), 7m));
        Add(Sql.If(Sql.True(), Sql.Value(true), false));

        Add(Sql.Value((int?)int.MinValue));
        Add(Sql.Literal((int?)null));
        Add(Sql.Value((long?)long.MaxValue));
        Add(Sql.Literal((long?)-1L));
        Add(Sql.Value((double?)2.25));
        Add(Sql.Literal((double?)null));
        Add(Sql.Value((decimal?)decimal.MinValue));
        Add(Sql.Literal((decimal?)3.50m));

        var methods = cases.Select((test,i) => $"object Q{i}(OrmSession s) => Sql.Select({test.Source}).First(s);");
        const string negatives = """
            object Mismatched(OrmSession s) => Sql.Select(Sql.If(Sql.Unknown(), Sql.Value("v", SqlTypes.Text), Sql.Value<string?>("b"))).First(s);
            object UnknownType(OrmSession s, SqlType<int> type) => Sql.Select(Sql.Iif(Sql.True(), 1, 2, type)).First(s);
            """;
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class C {" +
            string.Join("\n", methods) + negatives + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: "ConditionalFunctions.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count + 2 || sites[^2].Diagnostic?.Code != "ORMPC008" || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidOperationException("Unexpected conditional diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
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
