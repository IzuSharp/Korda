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


internal static class DeclaredFragmentCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            using System.Collections.Generic;
            class Fragments
            {
                int Query(OrmSession s) => Sql.ResultQuery(SqliteProfile.Create(),"SELECT 41 AS n",Sql.Select(Sql.One().As("n")).Projection).First(s);
                int Frozen(OrmSession s) => Sql.ResultQuery(Sql.Fragment(SqliteProfile.Create(),"SELECT {0} AS n",SqlTemplatePart.From(Sql.Literal(42))),Sql.Select(Sql.One().As("n")).Projection).First(s);
                int Method(OrmSession s) => Sql.Fragment(SqliteProfile.Create(),"SELECT {0} AS n",SqlTemplatePart.From(Sql.Literal(43))).AsQuery(Sql.Select(Sql.One().As("n")).Projection).First(s);
                int Declared(OrmSession s) => Sql.Select(Sql.Fragment(SqliteProfile.Create(),"41 + 1").AsField(SqlTypes.Int32)).First(s);
                int Witness(OrmSession s) => Sql.Select(Sql.Fragment(SqliteProfile.Create()," {0} ",SqlTemplatePart.From(Sql.One())).AsField(SqlTypes.Int32)).First(s);
                int Inferred(OrmSession s) => Sql.Select(Sql.Fragment(SqliteProfile.Create(),"{0}",SqlTemplatePart.From(Sql.One())).AsField<int>()).First(s);
                DynamicRecord Untyped(OrmSession s) => Sql.SelectDynamic(Sql.Fragment(SqliteProfile.Create(),"{0}",SqlTemplatePart.From(Sql.One())).AsField()).First(s);
                int From(OrmSession s) => Sql.Select(Sql.One()).From(Sql.Fragment(SqliteProfile.Create(),"(SELECT 1 AS n)").AsTable("f",Sql.Select(Sql.One().As("n")).Projection.Shape)).First(s);
                int List(OrmSession s) => Sql.ResultQuery(SqliteProfile.Create(),"SELECT 41 AS n WHERE 2 IN ({0})",Sql.Select(Sql.One().As("n")).Projection,SqlTemplatePart.List(SqlTemplatePart.From(Sql.One()),SqlTemplatePart.From(Sql.Two()))).First(s);
                int Enumerable(OrmSession s) => Sql.ResultQuery(SqliteProfile.Create(),"SELECT 41 AS n WHERE 2 IN ({0})",Sql.Select(Sql.One().As("n")).Projection,SqlTemplatePart.List((IEnumerable<SqlTemplatePart>)new[]{SqlTemplatePart.From(Sql.One()),SqlTemplatePart.From(Sql.Two())})).First(s);
                bool Effect(OrmSession s) => Sql.Select(Sql.Literal(Sql.Command(SqliteProfile.Create(),"DELETE FROM items WHERE 1=0").DeclaredResult is null)).First(s);
                int MysqlStorage(OrmSession s) => Sql.CreateTable("items").Column(Sql.Name("n"),SqlTypes.Int32).Storage(Sql.Fragment(MySqlProfile.Create(0),"ENGINE=InnoDB")).ToCommand().Execute(s);
                int PgStorage(OrmSession s) => Sql.CreateTable("items").Column(Sql.Name("n"),SqlTypes.Int32).Storage(PostgreSqlProfile.Create(),"WITH (fillfactor={0})",Sql.Literal(75)).ToCommand().Execute(s);
                int MariaStorage(OrmSession s) => Sql.CreateTable("items").Column(Sql.Name("n"),SqlTypes.Int32).Storage(MariaDbProfile.Create(0),"ENGINE=InnoDB",new SqlTemplatePart[]{}).ToCommand().Execute(s);
                int Wrong(OrmSession s) => Sql.Select(Sql.Fragment(SqliteProfile.Create(),"41 + 1").AsField<int>()).First(s);
                bool Guard(OrmSession s) => Sql.Select(Sql.Literal(Sql.Command(SqliteProfile.Create(),"DELETE FROM items").DeclaredResult is null)).First(s);
                int QueryText(OrmSession s,string sql) => Sql.ResultQuery(SqliteProfile.Create(),sql,Sql.Select(Sql.One()).Projection).First(s);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text,path:Path.GetFullPath("DeclaredFragments.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var sites=FluentFrontend.Analyze(compilation,tree,tree.FilePath,Convert.ToHexStringLower(text.GetChecksum().AsSpan()),SqlPrecompilePolicy.Require,
            [..profiles.Select(p=>p with { Opportunistic=true })],catalog.Bindings,catalog.Matches,default);
        if(sites.Length!=17) throw new InvalidDataException("Missing a declared SQL role: "+sites.Length);
        var edits=new List<SiteReplacement>();
        for(int i=0;i<14;i++)
        {
            var site=sites[i];var plan=site.Plan ?? throw new InvalidDataException(code.Substring(site.Site.SourceSpan.Start,site.Site.SourceSpan.Length)+" "+site.Diagnostic);
            if (i is 3 or 4 && plan.StructuralQuery?.ReceiverOperations.Values.Contains(i==3 ? "declared.field" : "declared.inferred-field") != true) throw new InvalidDataException("Incorrect fragment witness route.");
            if(!CompiledSiteEmitter.TryEmit(compilation,plan,out var edit,out var why)) throw new InvalidDataException(why);
            edits.Add(edit);
        }
        if (sites[14].Plan is not null || sites[14].Diagnostic?.Code != "ORMPC008" || sites[15].Plan is not null || sites[15].Diagnostic?.Code != "ORMPC008" ||
            sites[16].Plan is not null || sites[16].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("An invalid or unknown declared SQL input lost its disposition.");
        RewriteVerifier.Apply(compilation,edits);
    }
}
