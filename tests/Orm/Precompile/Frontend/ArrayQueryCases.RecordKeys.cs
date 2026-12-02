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

internal static partial class ArrayQueryCases
{
    private static void VerifyRecordKeys(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm; using Korda.Orm.Execution;
            class KeyConsumer
            {
                int ReversedKey(DynamicRecord input, OrmSession s)
                {
                    var table = Table.Define(Sql.Name("records"), [new TableKeyDefinition(["b","a"], true, true)]);
                    var row = Sql.TableRow(table, Sql.SelectDynamic(table.Column("a", SqlTypes.Text),
                        table.Column("other", SqlTypes.Text), table.Column("b", SqlTypes.Text)).Projection);
                    return Sql.Select(Sql.One()).Where(row.Record(input).Key().ValuesRow.Eq(
                        Sql.Row(new IField[] { Sql.Literal("last"), Sql.Literal("first") }))).FirstOrDefault(s);
                }
                int NoPrimary(DynamicRecord input, OrmSession s)
                {
                    var table = Table.Define(Sql.Name("records"), [new TableKeyDefinition(["a"], false, true)]);
                    var row = Sql.TableRow(table, Sql.Select(table.Column("a", SqlTypes.Text)).Projection);
                    return Sql.Select(Sql.One()).Where(row.Record(input).Key().ValuesRow.Eq(Sql.Row(new IField[] { Sql.Literal("first") }))).FirstOrDefault(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("TableRecordKeys.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 2 || sites[0].Plan is not { } plan || sites[1].Diagnostic?.Code != "ORMPC008" ||
            plan.Captures.Length != 3 || plan.Variants.Single().Templates.Values.Any(template =>
                !template.Parameters.Select(p => p.Slot.Value).SequenceEqual([3L, 1L])))
            throw new InvalidDataException("The key must capture all three input columns and bind the last column before the first. " +
                string.Join("; ", sites.Select(x => x.Diagnostic?.ToString() ?? string.Join(",", x.Plan!.Variants.Single().Templates.Values.First().Parameters.Select(p => p.Slot.Value)))));
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var rewrite, out var failure)) throw new InvalidDataException(failure);
        RewriteVerifier.Apply(compilation, [rewrite]);
    }
}
