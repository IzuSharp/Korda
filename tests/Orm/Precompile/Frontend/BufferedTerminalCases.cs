using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class BufferedTerminalCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            class BufferedReader
            {
                List<int> Read(OrmSession session, int value) => Sql.Select(Sql.Value(value)).ToList(session);
                Task<List<int>> ReadAsync(OrmSession session, int value, CancellationToken token) =>
                    Sql.Select(Sql.Value(value)).ToListAsync(session, token);
                List<int> Bound(OrmSession session, int input)
                {
                    var slot = Sql.Param("p", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create())
                        .Bind(ParameterValues.Empty.With(slot, input)).ToList(session);
                }
                Task<List<int>> BoundAsync(OrmSession session, int input, CancellationToken token)
                {
                    var slot = Sql.Param("p", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create())
                        .Bind(ParameterValues.Empty.With(slot, input)).ToListAsync(session, token);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("BufferedReader.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            Korda.Orm.SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })],
            catalog.Bindings, catalog.Matches, default);
        string[] expected = ["execution.to-list", "execution.to-list-async", "execution.to-list", "execution.to-list-async"];
        if (sites.Length != expected.Length) throw new InvalidDataException("Buffered query terminal discovery changed.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, index) in sites.Select((site, index) => (site, index)))
        {
            var plan = site.Plan ?? throw new InvalidDataException(site.Diagnostic?.Message);
            if (catalog.Bindings.Single(b => b.DocumentationId == site.Site.TerminalSymbolId).OperationId != expected[index] || (plan.ExplicitScalar is not null) != (index >= 2))
                throw new InvalidDataException("The buffered query was bound to a different execution boundary.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason))
                throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
