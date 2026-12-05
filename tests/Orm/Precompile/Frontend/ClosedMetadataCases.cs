using System.Collections.Immutable;
using System.Text;
using System.Runtime.Loader;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ClosedMetadataCases
{
    internal static void Verify<T>(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string name,
        IReadOnlyList<(string Setup, string Result, T Expected)> positive, params (string Source, string Code)[] negative)
    {
        string resultType = typeof(T) == typeof(int) ? "int" : typeof(T) == typeof(bool) ? "bool" : throw new NotSupportedException(typeof(T).Name);
        var input = string.Join("\n", positive.Select((item, i) =>
            $"static {resultType} Q{i}(OrmSession s) {{ {item.Setup} return Sql.Select(Sql.Literal({item.Result})).Single(s); }}"));
        input += string.Join("\n", positive.Select((item, i) =>
            $"public static ({resultType}, Query<{resultType}>) Ordinary{i}() {{ {item.Setup} var observed = {item.Result}; return (observed, Sql.Select(Sql.Literal(observed))); }}"));
        input += string.Join("\n", negative.Select(n => n.Source));
        var text = SourceText.From("using System.Linq; using Korda.Orm; using Korda.Orm.Execution; class " + name + " {" + input + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath(name + ".cs"));
        var compilation = basis.AddSyntaxTrees(tree).WithAssemblyName(name + "Oracle");
        if (compilation.GetDiagnostics().FirstOrDefault(e => e.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success) throw new InvalidOperationException(string.Join("\n", emitted.Diagnostics));
        image.Position = 0;
        var ordinary = AssemblyLoadContext.Default.LoadFromStream(image).GetType(name)!;
        var ordinaryQueries = new Query<T>[positive.Count];
        for (int i = 0; i < positive.Count; i++)
        {
            var (observed, query) = ((T, Query<T>))ordinary.GetMethod("Ordinary" + i)!.Invoke(null, null)!;
            if (!Equals(observed, positive[i].Expected))
                throw new InvalidOperationException("Ordinary metadata result differed for " + positive[i].Result);
            ordinaryQueries[i] = query;
        }
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != positive.Count + negative.Length ||
            !sites.Skip(positive.Count).Select(site => site.Diagnostic?.Code).SequenceEqual(negative.Select(n => n.Code)))
            throw new InvalidOperationException(string.Join("\n", sites.Skip(positive.Count).Select(site => $"{site.Site.Root.Syntax}: {site.Diagnostic?.Code} {site.Diagnostic?.Message} {site.Diagnostic?.OperationId}")));
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < positive.Count; i++)
        {
            var planSite = sites[i];
            var sample = positive[i];
            var plan = planSite.Plan ?? throw new InvalidOperationException(sample.Result + ": " + planSite.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(ordinaryQueries[i], profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Result, expected.Parameters, expected.ListParameters);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason) || replacement is null)
                throw new InvalidOperationException(sample.Result + ": " + reason);
            replacements.Add(replacement);
        }
        _ = RewriteVerifier.Apply(compilation, replacements);
    }
}
