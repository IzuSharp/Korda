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

internal static class BoundCommandEntryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Entries
            {
                ExecutionCommand Row(CommandOptions options, CompiledMapping<int> mapping)
                {
                    var n = Sql.Param("v", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Value(n)), SqliteProfile.Create())
                        .Bind(ParameterValues.Empty.With(n, 7)).AsCommand(mapping: mapping, options: options);
                }
                ExecutionCommand Write(CommandOptions options)
                {
                    var t = Table.Define(Sql.Name("entry_rows"));
                    var v = t.Column("v",SqlTypes.Int32);
                    var n = Sql.Param("v",SqlTypes.Int32);
                    return SqlRenderer.RenderAndBind(Sql.Update(t).Set(v,n).AllRows(), SqliteProfile.Create(),
                        ParameterValues.Empty.With(n, 8)).AsCommand(options);
                }
                ExecutionCommand Combined()
                {
                    var n = Sql.Param("v", SqlTypes.Int32);
                    return SqlRenderer.RenderAndBind(Sql.Select(Sql.Value(n)), SqliteProfile.Create()).AsCommand();
                }
                ExecutionCommand Escaped(BoundCommand<int> command) => command.AsCommand();
                ExecutionCommand EscapedWrite(BoundMutation command) => command.AsCommand();
                int Dispatch(ExecutionCommand entry, OrmSession session) => entry.Execute(session);
                System.Threading.Tasks.Task<int> DispatchAsync(ExecutionCommand entry, OrmSession session) =>
                    entry.ExecuteAsync(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("BoundEntries.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites.Any(s => s.Site.TerminalSymbolId.Contains("ExecutionCommandExtensions.Execute", StringComparison.Ordinal)))
                throw new InvalidDataException("Dispatching an existing execution command started a new Fluent SQL region.");
            var entries = sites.Where(s => s.Site.TerminalSymbolId.Contains("ExecutionCommandExtensions.AsCommand", StringComparison.Ordinal)).ToArray();
            if (entries.Length != 5 || entries.Skip(3).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC003"))
                throw new InvalidDataException("An escaped entry must retain its original transfer: " + string.Join(", ", entries.Select(e => e.Diagnostic?.Code)));
            var edits = new List<SiteReplacement>();
            foreach (var site in entries.Take(3))
            {
                var plan = site.Plan ?? throw new InvalidDataException(site.Site.Root.Syntax + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
                if (plan.BindingBoundaries.Single().OwnershipProof != OwnershipProof.SingleUseRegion ||
                    !CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out _) ||
                    !edit.GeneratedSource.Contains("plan.AsCommand(in args, options", StringComparison.Ordinal))
                    throw new InvalidDataException("An owned bound entry must transfer the pure-validated compiled arguments.");
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
