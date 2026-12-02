using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ParameterHandleCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] factories = ["Sql.Param<int>()", "Sql.Param(SqlTypes.Int32)", "Sql.Param(Sql.Literal(5))",
            "Sql.Param<int>(\"score\")", "Sql.Param(\"score\", Sql.Literal(5))"];
        var methods = factories.Select((factory, i) => $"int Q{i}(OrmSession s, System.Func<Param<int>,ParameterValues> values) {{" +
            $"var p={factory}; return SqlRenderer.Render(Sql.Select(Sql.Value(p)),SqliteProfile.Create()).Bind(values(p)).First(s); }}");
        var source = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class TypedSlots { " +
            string.Join("\n", methods) + " }", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("TypedSlots.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default)
            .Where(site => site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.Execution.QueryExecutionExtensions.First`", StringComparison.Ordinal)).ToArray();
        if (sites.Length != factories.Length) throw new InvalidDataException("Missing scalar binding sites.");
        var edits = new List<SiteReplacement>();
        var handle = Sql.Param<int>();
        var expected = SqlRenderer.Render(Sql.Select(Sql.Value(handle)), SqliteProfile.Create()).Id;
        foreach (var (factory, site) in factories.Zip(sites))
        {
            var plan = site.Plan ?? throw new InvalidDataException(factory + ": " + site.Diagnostic);
            if (!plan.Variants.Single().Templates.Values.Any(template => template.TemplateId == expected))
                throw new InvalidDataException("Explicit values lost the slot descriptor from " + factory);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var error)) throw new InvalidDataException(error);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
