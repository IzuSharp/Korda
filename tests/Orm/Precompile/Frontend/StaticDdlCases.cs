using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class StaticDdlCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        StructuralDdlCases.Verify(basis, profiles);
        const string code = """
            using System.Threading;
            using System.Threading.Tasks;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class DdlSites {
                const string Name = "Mi x.\"ed";
                int Table(OrmSession s) => Sql.DropTable(name: Name).ToCommand().Execute(s);
                Task<int> TableIf(OrmSession s, CancellationToken t) => DdlExecutionExtensions.ExecuteAsync(cancellationToken: t, session: s,
                    command: DdlOperations.ToCommand(builder: Sql.DropTableIfExists(Name)));
                int View(OrmSession s) => Sql.DropView(Name).ToCommand().Execute(s);
                Task<int> ViewIf(OrmSession s) => Sql.DropViewIfExists(Name).ToCommand().ExecuteAsync(s);
                int Dynamic(OrmSession s, string name) => Sql.DropTable(name).ToCommand().Execute(s);
                int Empty(OrmSession s) => Sql.DropTableIfExists("").ToCommand().Execute(s);
                int Null(OrmSession s) => Sql.DropTableIfExists((string)null!).ToCommand().Execute(s);
                int LateName(OrmSession s, string name) =>
                    Sql.AlterTable(Sql.Name("target")).RenameTo(Sql.Name(name)).ToCommand().Execute(s);
                int DuplicateAction(OrmSession s) =>
                    Sql.AlterTable("target").RenameTo("next").RenameTo("again").ToCommand().Execute(s);
                int Opaque(OrmSession s, DdlCommand command) => command.Execute(s);
                int ForeignField(OrmSession s)
                {
                    var target = Korda.Orm.Table.Define(Sql.Name("same"));
                    var other = Korda.Orm.Table.Define(Sql.Name("same"));
                    return Sql.CreateIndex("i").On(target, new IField[] { target.Column("id", SqlTypes.Int32) })
                        .Include(new IField[] { other.Column("next", SqlTypes.Int32) }).ToCommand().Execute(s);
                }
                int Reassigned(OrmSession s)
                {
                    var target = Korda.Orm.Table.Define(Sql.Name("before"));
                    target = Korda.Orm.Table.Define(Sql.Name("after"));
                    return Sql.CreateIndex("i").On(target, new IField[] { target.Column("id", SqlTypes.Int32) }).ToCommand().Execute(s);
                }
                int DynamicModel(OrmSession s, string text) =>
                    Sql.CreateView("checked").As(Sql.Select(Sql.One())).WithOrReplace(
                        Sql.DropTable(text).GetTemporary()).ToCommand().Execute(s);

            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DdlSites.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        const string name = "Mi x.\"ed";
        DdlCommand[] expected = [Sql.DropTable(name).ToCommand(), Sql.DropTableIfExists(name).ToCommand(),
            Sql.DropView(name).ToCommand(), Sql.DropViewIfExists(name).ToCommand()];
        if (!sites.Skip(expected.Length).Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004", "ORMPC008", "ORMPC003", "ORMPC008", "ORMPC004", "ORMPC004"]))
            throw new Exception("Dynamic, invalid or unowned DDL produced the wrong diagnostic: " + string.Join(", ", sites.Select(s => s.Diagnostic?.Code)));
        var edits = new List<SiteReplacement>();
        foreach (var (site, command) in sites.Zip(expected))
        {
            var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var ordinary = SqlRenderer.Render(command, profile.Profile);
                var actual = plan.Variants.Single().Templates[profile.Name];
                if (actual.Sql != ordinary.Sql || ordinary.Id != actual.TemplateId || actual.Result is not null ||
                    actual.SessionRequirement != ordinary.SessionRequirement || actual.RequiresZeroRowsets != ordinary.RequiresZeroRowsets ||
                    !actual.Parameters.IsEmpty || !actual.AppliedRuleIds.SequenceEqual(ordinary.AppliedRuleIds))
                    throw new Exception("Compiled DDL changed the SQL, requirement or command shape on " + profile.Name);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
