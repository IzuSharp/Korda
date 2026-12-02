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

internal static class RetainedValuesCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class ValuesQuery
            {
                static List<Row<int, string, long>> Read(OrmSession session)
                {
                    var row = Sql.Row(Sql.Literal(2), Sql.Literal("x", SqlTypes.Text), Sql.Literal(3L));
                    var table = Sql.Values(row, row);
                    var count = table.Column("c1", SqlTypes.Int32);
                    var label = table.Column("c2", SqlTypes.Text);
                    var weight = table.Column("c3", SqlTypes.Int64);
                    return Sql.Select(count, label, weight).From(table).ToList(session);
                }
                static List<int> OtherOwner(OrmSession session)
                {
                    var other = Sql.Values(Sql.Row(Sql.One()));
                    var table = Sql.Values(Sql.Row(Sql.One()));
                    var field = other.Column("c1", SqlTypes.Int32);
                    return Sql.Select(field).From(table).ToList(session);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RetainedValues.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 2 || sites[0].Plan is not { } plan || sites[1].Plan is not null)
            throw new InvalidOperationException("Retained VALUES ownership: " + string.Join(", ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
        var ordinaryRow = Sql.Row(Sql.Literal(2), Sql.Literal("x", SqlTypes.Text), Sql.Literal(3L));
        var table = Sql.Values(ordinaryRow, ordinaryRow);
        var ordinary = Sql.Select(table.Column("c1", SqlTypes.Int32), table.Column("c2", SqlTypes.Text), table.Column("c3", SqlTypes.Int64)).From(table);
        foreach (var profile in profiles)
            if (plan.Variants.Single().Templates[profile.Name].TemplateId != SqlRenderer.Render(ordinary, profile.Profile).Id)
                throw new InvalidOperationException("A retained VALUES projection changed its ordered result on " + profile.Name);
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason) || replacement is null)
            throw new InvalidOperationException(reason);
        _ = RewriteVerifier.Apply(compilation, [replacement]);
    }
}
