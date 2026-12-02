using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class ArrayQueryCases
{
    internal static void VerifyRecordOrigins(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Origins
            {
                bool Declaration(OrmSession s) => Sql.Select(Sql.Literal(Sql.Composite<int>(Sql.Name("record_pair"),
                    static n => n, Sql.CompositeAttribute("first",SqlTypes.Int32)).Constructor(Sql.One()).Declaration.IsSqlUsable)).Single(s);

                int Stored(Func<DynamicRecord> input, OrmSession s)
                {
                    var table=Table.Define(Sql.Name("origins"));
                    var schema=Sql.TableRow(table, Sql.Select(table.Column("k",SqlTypes.Int32)).Projection);
                    var record=schema.Record(input());
                    return Sql.Select(Sql.One()).From(record.Table).First(s);
                }

                int Unknown(SqlTableRecord<int> record, OrmSession s) =>
                    Sql.Select(Sql.One()).From(record.Table).First(s);
            }
            """;
        var text=SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree=CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RecordOrigins.cs"));
        var compilation=basis.AddSyntaxTrees(tree);
        var catalog=MethodBindingCatalog.Core;
        var sites=FluentFrontend.Analyze(compilation,tree,tree.FilePath,Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require,profiles,catalog.Bindings,catalog.Matches,default);
        if (sites.Length != 3 || sites[2].Plan is not null || sites[2].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("Expected two closed origins and a rejected table-record parameter: " +
                string.Join(" | ", sites.Select(site => site.Diagnostic?.Code + " " + site.Diagnostic?.Message)));
        var edits=new List<SiteReplacement>();
        foreach(var site in sites.Take(2))
        {
            if(site.Plan is not { } plan) throw new InvalidDataException(site.Diagnostic?.Code+" "+site.Diagnostic?.Message);
            if(!CompiledSiteEmitter.TryEmit(compilation,plan,out var edit,out var failure)) throw new InvalidDataException(failure);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation,edits);
        foreach (var method in catalog.Bindings.Where(b => b.ResultRuleId == "composite.record-origin"))
        {
            if (method.SourceAliases is not [var alias] || alias == method.OperationId)
                throw new InvalidDataException("A shared record property lost its second pinned source operation.");
        }
    }
}
