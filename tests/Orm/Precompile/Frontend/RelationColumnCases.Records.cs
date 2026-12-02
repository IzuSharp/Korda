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

internal static partial class RelationColumnCases
{
    internal static void VerifyRecords(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] queries =
        [
            "Sql.TableFrom(first)",
            "Sql.TableFrom(first,second)",
            "Sql.TableFrom((System.Collections.Generic.IEnumerable<SqlTableRecord<Korda.Orm.Row<int,string>>>)new[]{second,first})",
            "Sql.TableFrom(first,first)",
            "source.Column",
            "Sql.TableFrom(supplied)",
        ];
        var sources = queries.Select((q,i) => $$"""
            int M{{i}}(OrmSession s,System.Func<DynamicRecord> read,SqlTableRecord<Row<int,string>> supplied)
            {
                var physical=Table.Define(Sql.Name("materialized"));
                var schema=Sql.TableRow(physical,Sql.Select(physical.Column("k",SqlTypes.Int32),physical.Column("label",SqlTypes.Text)).Projection);
                var first=schema.Record(read()); var second=schema.Record(read());
                {{(q == "source.Column" ? "var source=Sql.TableFrom(second,first); return Sql.Select(source.Column(\"k\",SqlTypes.Int32)).From(source).First(s);" : "return Sql.Select(Sql.One()).From("+q+").First(s);")}}
            }
            """);
        var text = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Sources {"+string.Join("\n", sources)+"}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("MaterializedRecords.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n",errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != queries.Length) throw new InvalidDataException("Lost a record-table query.");
        var edits = new List<SiteReplacement>();
        int[] expected = [2,4,4,2,4];
        for (int i=0;i<expected.Length;i++)
        {
            var plan = sites[i].Plan ?? throw new InvalidDataException(queries[i]+" "+sites[i].Diagnostic);
            if (plan.Captures.Length != expected[i] || plan.Variants.Single().Templates.Count == 0)
                throw new InvalidDataException(queries[i]+": unexpected number of distinct frozen record fields "+plan.Captures.Length);
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit,out var why)) throw new InvalidDataException(queries[i]+" "+why);
            edits.Add(edit);
        }
        if (sites[^1].Plan is not null || sites[^1].Diagnostic?.Code != "ORMPC004") throw new InvalidDataException("An unknown record shape needs its ordinary path.");
        RewriteVerifier.Apply(compilation,edits);
    }
}
