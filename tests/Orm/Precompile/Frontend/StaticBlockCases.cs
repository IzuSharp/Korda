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

internal static class StaticBlockCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Blocks {
                int Empty(OrmSession s) => Sql.Begin().Execute(s);
                Task<int> Nested(OrmSession s, CancellationToken token) =>
                    Sql.Begin(Sql.NullStatement(), Sql.Begin(Sql.NullStatement())).ExecuteAsync(s, token);
                int Sequence(OrmSession s) => Sql.Begin((IEnumerable<SqlStatement>)new SqlStatement[] { Sql.NullStatement() }).Execute(s);
                int Inspection(OrmSession s) => Sql.Begin(Sql.Begin(Sql.NullStatement(), Sql.NullStatement()).Statements).Execute(s);
                int Definition(OrmSession s) => Sql.Begin(Sql.Statement(Sql.CreateTable("block_data").Column("id", SqlTypes.Int32).ToCommand())).Execute(s);
                int Change(OrmSession s) {
                    var target = Table.Define(Sql.Name("block_data"));
                    return Sql.Begin(Sql.Statement(Sql.DeleteFrom(target).Where(Sql.False()))).Execute(s);
                }
                int Collection0(OrmSession s) => Sql.Queries(new IStatementPart[] { Sql.NullStatement() }).Concat(Sql.Queries((IEnumerable<IStatementPart>)new IStatementPart[] { Sql.NullStatement() })).Block().Execute(s);
                int Collection1(OrmSession s) => Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement())).Queries()).Block().Execute(s);
                int Collection2(OrmSession s) => Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement())).Statements).Block().Execute(s);
                int Collection3(OrmSession s) => Sql.Queries(Sql.Queries(Sql.Begin(Sql.NullStatement())).QueryStream()).Block().Execute(s);
                int Collection4(OrmSession s) => Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement()))[Sql.Queries(Sql.NullStatement()).Count]).Block().Execute(s);
                int Collection5(OrmSession s) => Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement()))[Sql.Queries().GetEnumerator().MoveNext() ? 1 : 0]).Block().Execute(s);
                int OutOfRange(OrmSession s) => Sql.Queries(Sql.Queries(Sql.NullStatement())[1]).Block().Execute(s);
                int RowInBlock(OrmSession s) => Sql.Queries(Sql.Select(Sql.One())).Block().Execute(s);
                int UnknownList(OrmSession s, IEnumerable<IStatementPart> parts) => Sql.Queries(parts).Block().Execute(s);
                int Dynamic(OrmSession s, IEnumerable<SqlStatement> source) => Sql.Begin(source).Execute(s);
                int Opaque(OrmSession s, Mutation change) => Sql.Begin(Sql.Statement(change)).Execute(s);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("StaticBlocks.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        ImmutableArray<FrontendSite> Analyze(ImmutableArray<ProfileCandidate> candidates) => FluentFrontend.Analyze(compilation,
            tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
            candidates, catalog.Bindings, catalog.Matches, default);
        var sites = Analyze([.. profiles.Select(profile => profile with { Opportunistic = true })]);
        foreach (var unsupported in profiles.Where(profile => profile.Profile.Family is DatabaseFamily.Sqlite or DatabaseFamily.MySql))
            if (Analyze([unsupported])[0].Diagnostic?.Code != "ORMPC009")
                throw new Exception("An explicitly required unsupported block profile lost its refusal.");
        var target = Table.Define(Sql.Name("block_data"));
        SqlStatement[] expected = [Sql.Begin(), Sql.Begin(Sql.NullStatement(), Sql.Begin(Sql.NullStatement())),
            Sql.Begin((IEnumerable<SqlStatement>)new SqlStatement[] { Sql.NullStatement() }),
            Sql.Begin(Sql.Begin(Sql.NullStatement(), Sql.NullStatement()).Statements),
            Sql.Begin(Sql.Statement(Sql.CreateTable("block_data").Column("id", SqlTypes.Int32).ToCommand())),
            Sql.Begin(Sql.Statement(Sql.DeleteFrom(target).Where(Sql.False()))),
            Sql.Queries(new IStatementPart[] { Sql.NullStatement() }).Concat(Sql.Queries((IEnumerable<IStatementPart>)new IStatementPart[] { Sql.NullStatement() })).Block(),
            Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement())).Queries()).Block(),
            Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement())).Statements).Block(),
            Sql.Queries(Sql.Queries(Sql.Begin(Sql.NullStatement())).QueryStream()).Block(),
            Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement()))[Sql.Queries(Sql.NullStatement()).Count]).Block(),
            Sql.Queries(Sql.Queries(Sql.NullStatement(), Sql.Begin(Sql.NullStatement()))[Sql.Queries().GetEnumerator().MoveNext() ? 1 : 0]).Block()];
        if (!sites.Skip(expected.Length).Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC008", "ORMPC004", "ORMPC004", "ORMPC004"]))
            throw new Exception("Unknown statement sequences and mutations must retain their ordinary construction.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, statement) in sites.Zip(expected))
        {
            var plan = site.Plan ?? throw new Exception("Static control block " + site.Site.Root.Syntax + ": " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            var templates = plan.Variants.Single().Templates;
            foreach (var profile in profiles)
            {
                RenderedMutationTemplate ordinary;
                try { ordinary = SqlRenderer.Render(statement, profile.Profile); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-004" &&
                    error.Operation == (profile.Profile.Family == DatabaseFamily.Sqlite ? "sqlite.anonymous-block" : "mysql.anonymous-block.requires-stored-program"))
                {
                    if (templates.ContainsKey(profile.Name)) throw new Exception("A block compiled for an unsupported profile.");
                    continue;
                }
                if (!templates.TryGetValue(profile.Name, out var actual) || ordinary.Id != actual.TemplateId || ordinary.Sql != actual.Sql ||
                    ordinary.SessionRequirement != actual.SessionRequirement || ordinary.RequiresZeroRowsets != actual.RequiresZeroRowsets ||
                    !actual.Parameters.IsEmpty || !ordinary.AppliedRuleIds.SequenceEqual(actual.AppliedRuleIds))
                    throw new Exception("The compiled block changed its SQL, session requirement or layout on " + profile.Name);
                FamilyRenderParity.Check(plan, actual, ordinary.Id, ordinary.Sql, null, ordinary.Parameters, ordinary.ListParameters);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
