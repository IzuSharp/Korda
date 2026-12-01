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

internal static class IdentifierInspectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile,string> Expected)>();
        void Add<T>(Field<T> literal, [CallerArgumentExpression(nameof(literal))] string source = "") =>
            cases.Add((source, profile => SqlRenderer.Render(Sql.Select(literal), profile).Id.ToString()));
        Add(Sql.Literal(Sql.Name("a.b", "名", "c").First(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Name("a.b", "名", "c").Qualifier()!.Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Name(Sql.QuotedName("c.d"), Sql.SystemName("内"), Sql.UnquotedName("abc")).PartsCount()));
        Add(Sql.Literal(Sql.Name("a").Append(Sql.QuotedName("b.c")).Append("d").UnqualifiedName().Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.Name("ab").Empty()));
        Add(Sql.Literal(Sql.Name("a", "B").EqualsIgnoreCase(Sql.Name("A", "b"))));
        Add(Sql.Literal(Sql.Name("a", "B").EqualsIgnoreCase(Sql.Name("a.B"))));
        Add(Sql.Literal(Sql.Name("a").CompareTo(Sql.Name("Z"))));
        Add(Sql.Literal(Sql.Name("a").QualifierQualified()));
        Add(Sql.Literal(Sql.Name("a", "b", "c").QualifierQualified()));
        Add(Sql.Literal(Sql.Name("a").Qualified()));
        Add(Sql.Literal(Sql.Name("a", "b").Qualified()));
        Add(Sql.Literal((int)Sql.Name("a").Quoted()));
        Add(Sql.Literal((int)Sql.Name("a").QuotedName().Quoted()));
        Add(Sql.Literal((int)Sql.UnquotedName("x", "y").Quoted()));
        Add(Sql.Literal((int)Sql.Name("x").UnquotedName().Quoted()));
        Add(Sql.Literal((int)Sql.SystemName("x", "y").Quoted()));
        Add(Sql.Literal((int)Sql.QuotedName("x").Append(Sql.SystemName("y")).Quoted()));
        Add(Sql.Literal(Sql.Name((IEnumerable<string>)new[] { "schema", "field" }).Last(), SqlTypes.Text));
        Add(Sql.Literal(Sql.QuotedName((IEnumerable<string>)new[] { "quoted.1" }).First(), SqlTypes.Text));
        Add(Sql.Literal((int)Sql.SystemName((IEnumerable<string>)new[] { "engine", "v1" }).Quoted()));
        Add(Sql.Literal((int)Sql.UnquotedName((IEnumerable<string>)new[] { "schema", "ok" }).Quoted()));
        var methods = cases.Select((c,i) => $"object Q{i}(OrmSession s) => Sql.Select({c.Source}).First(s);");
        const string rejections = """
            object Dynamic(OrmSession s, string runtime) => Sql.Select(Sql.Literal(Sql.Name(runtime).Last(), SqlTypes.Text)).First(s);
            object Enumerable(OrmSession s, IEnumerable<string> runtime) => Sql.Select(Sql.Literal(Sql.Name(runtime).PartsCount())).First(s);
            object ForgedCast(OrmSession s) => Sql.Select(Sql.Literal(Sql.Name((IEnumerable<string>)(object)new object[]{"x"}).First(), SqlTypes.Text)).First(s);
            object InvalidBare(OrmSession s) => Sql.Select(Sql.Literal(Sql.UnquotedName("a,b").Last(), SqlTypes.Text)).First(s);
            object MissingQualifier(OrmSession s) => Sql.Select(Sql.Literal(Sql.Name("a").Qualifier()!.Last(), SqlTypes.Text)).First(s);
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; using System.Collections.Generic; class C {" +
            string.Join("\n", methods) + rejections + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Identifiers.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count + 5 ||
            !sites.Skip(cases.Count).Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC004"]))
            throw new InvalidOperationException("Unexpected identifier diagnostics: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        foreach (var (site, sample) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(sample.Source + ": " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                if (!plan.Captures.IsEmpty || plan.Variants.Single().Templates[profile.Name].TemplateId.ToString() != sample.Expected(profile.Profile))
                    throw new InvalidOperationException(profile.Name + ": identifier spelling or value changed for " + sample.Source);
            }
        }
    }
}
