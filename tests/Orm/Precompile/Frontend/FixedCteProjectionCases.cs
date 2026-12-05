using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class FixedCteProjectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var methods = new List<string>();
        int sample = 0;
        for (int degree = 1; degree <= 22; degree++)
        {
            string aliases = string.Join(",", Enumerable.Range(1, degree).Select(i => $"\"c{i}\""));
            string values = string.Join(",", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i + 100})"));
            foreach (string mode in new[] { "As", "AsMaterialized", "AsNotMaterialized" })
            {
                string declarations = $"var t = Sql.Name(\"test\").Fields({aliases}).{mode}(Sql.Select({values})); var r = t.As(\"row\");";
                string query = $"Sql.Select(r.Column(\"c{degree}\", SqlTypes.Int32)).From(r).With(t)";
                methods.Add($"public static Query<int> Ordinary{sample}() {{ {declarations} return {query}; }}");
                methods.Add($"public static int Execute{sample}(OrmSession s) {{ {declarations} return {query}.Single(s); }}");
                sample++;
            }
        }
        foreach (string suffix in new[] { "", ".Materialize(CteMaterialization.Materialized)", ".Materialize(CteMaterialization.NotMaterialized)" })
        {
            string declarations = $"var t = Sql.Cte(\"q\", Sql.Select(Sql.Literal(type:SqlTypes.Int32, value:12).As(\"entry\")).Where(Sql.False())){suffix}; var r = t.As(\"r\");";
            const string query = "Sql.Select(r.Column(\"entry\", SqlTypes.Int32)).From(r).With(t)";
            methods.Add($"public static Query<int> Ordinary{sample}() {{ {declarations} return {query}; }}");
            methods.Add($"public static int Execute{sample}(OrmSession s) {{ {declarations} return {query}.Single(s); }}");
            sample++;
        }
        const string rawAlias = "\"\"\"\nentry\n\"\"\"";
        string rawDeclaration = $"var t = Sql.Cte(\"q\", Sql.Select(Sql.Literal(19).As({rawAlias}))); var r = t.As({rawAlias});";
        const string rawQuery = "Sql.Select(r.Column(\"entry\", SqlTypes.Int32)).From(r).With(t)";
        methods.Add($"public static Query<int> Ordinary{sample}() {{ {rawDeclaration} return {rawQuery}; }}");
        methods.Add($"public static int Execute{sample}(OrmSession s) {{ {rawDeclaration} return {rawQuery}.Single(s); }}");
        methods.Add("public static int AfterRawLiteral() => 19;");
        sample++;
        const string header = "Sql.WithRecursive(\"prior\", \"inner\").As(Sql.Select(Sql.Literal(77)))";
        for (int degree = 1; degree <= 22; degree++)
        {
            string aliases = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"\"out{i}\""));
            string values = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i})"));
            foreach (string projection in new[] { "Select", "SelectDistinct" })
                AddPrefixedCase($"{header}.{projection}({values})", aliases, $"out{degree}");
        }
        for (int degree = 1; degree <= 22; degree++)
        {
            string aliases = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"\"out{i}\""));
            string values = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i + 11})"));
            string slots = string.Join(", ", Enumerable.Range(1, degree).Select(i => $"Sql.Literal({i + 100}).As(\"logical{i}\")"));
            AddPrefixedCase($"Sql.Select({values}).Coerce({slots})", aliases, $"out{degree}");
        }
        AddPrefixedCase("Sql.Select(Sql.Literal(23)).Coerce(Sql.Select(Sql.Literal(1000)).Projection)", "\"n\"", "n");
        foreach (string mapped in new[] { "new IField[] { Sql.Literal(91), Sql.Literal(92) }",
            "(System.Collections.Generic.IEnumerable<IField>)new IField[] { Sql.Literal(91), Sql.Literal(92) }" })
            AddPrefixedCase($"Sql.Select(Sql.Literal(31), Sql.Literal(32)).Coerce({mapped})", "new string[] { \"a\", \"b\" }", "b");
        AddPrefixedCase(header + ".SelectOne()", "\"one\"", "one");
        AddPrefixedCase(header + ".SelectZero()", "\"zero\"", "zero");
        void AddPrefixedCase(string body, string aliases, string selected)
        {
            string declarations = $"var t = Sql.Name(\"outer_cte\").Fields({aliases}).As({body}); var r = t.As(\"r\");";
            string query = $"Sql.Select(r.Column(\"{selected}\", SqlTypes.Int32)).From(r).With(t)";
            methods.Add($"public static Query<int> Ordinary{sample}() {{ {declarations} return {query}; }}");
            methods.Add($"public static int Execute{sample}(OrmSession s) {{ {declarations} return {query}.Single(s); }}");
            sample++;
        }
        foreach (string factory in new[] { "With", "WithRecursive" })
        {
            string declarations = $"var t = Sql.{factory}(\"named\",\"a\",\"b\").As(Sql.Select(Sql.Literal(9),Sql.Literal(16))).Definition; var r = t.As(\"row\");";
            string query = "Sql.Select(r.Column(\"b\", SqlTypes.Int32)).From(r).With(t)";
            methods.Add($"public static Query<int> Ordinary{sample}() {{ {declarations} return {query}; }}");
            methods.Add($"public static int Execute{sample}(OrmSession s) {{ {declarations} return {query}.Single(s); }}");
            sample++;
        }
        const string negative = """
            public static int Escapes(OrmSession s) {
                var t = Sql.Name("q").Fields("n").As(Sql.Select(Sql.Literal(3)));
                var r = t.As("r");
                _ = r.Column("n", SqlTypes.Int32);
                return Sql.Select(r.Column("n", SqlTypes.Int32)).From(r).With(t).Single(s);
            }
            public static int Dynamic(OrmSession s, string key) {
                var t = Sql.Name("q").Fields("n").As(Sql.Select(Sql.Literal(3)));
                var r = t.As("r");
                return Sql.Select(r.Column(key, SqlTypes.Int32)).From(r).With(t).Single(s);
            }
            """;
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; public class ClosedCte {\n" + string.Join("\n", methods) + negative + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ClosedCte.cs"));
        var compilation = basis.WithAssemblyName("ClosedCteTests").AddSyntaxTrees(tree);
        using var buffer = new MemoryStream();
        var original = compilation.Emit(buffer);
        if (!original.Success) throw new InvalidOperationException(string.Join("\n", original.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        buffer.Position = 0;
        var ordinary = AssemblyLoadContext.Default.LoadFromStream(buffer).GetType("ClosedCte")!;
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != sample + 2 || sites[^1].Diagnostic?.Code != "ORMPC003" || sites[^2].Diagnostic?.Code != "ORMPC003")
            throw new InvalidOperationException("Unexpected unowned or dynamic CTE diagnostics.");
        var rewritten = new List<SiteReplacement>();
        for (int i = 0; i < sample; i++)
        {
            var site = sites[i]; var plan = site.Plan ?? throw new InvalidOperationException("CTE " + i + ": " + site.Diagnostic?.Message);
            var reference = (Query<int>)ordinary.GetMethod("Ordinary" + i, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
            foreach (var profile in profiles)
            {
                try
                {
                    var actual = SqlRenderer.Render(reference, profile.Profile);
                    var expected = plan.Variants.Single().Templates[profile.Name];
                    if (actual.Id != expected.TemplateId || actual.Sql != expected.Sql || !plan.Captures.IsEmpty)
                        throw new InvalidOperationException(profile.Name + ": fixed CTE shape changed at " + i);
                }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001")
                {
                    if (!site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name)) throw;
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason) || replacement is null)
                throw new InvalidOperationException("Cannot emit fixed CTE: " + reason);
            rewritten.Add(replacement);
        }
        var updated = RewriteVerifier.Apply(compilation, rewritten).SyntaxTrees.Single(t => t.FilePath == tree.FilePath);
        static int NextLine(SyntaxTree source) => source.GetRoot().DescendantTokens()
            .Single(t => t.ValueText == "AfterRawLiteral").GetLocation().GetMappedLineSpan().StartLinePosition.Line;
        if (NextLine(updated) != NextLine(tree))
            throw new InvalidOperationException("Moving multiline raw aliases changed the next user statement's source line.");
    }
}
