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

internal static class ExplicitSettingCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Options {
                int Names(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Set("sql_safe_updates", p), MySqlProfile.Create(0)).Bind(v).Execute(s);
                }
                System.Threading.Tasks.Task<int> Identifier(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    return SqlRenderer.RenderAndBind(Sql.Set(Sql.Name("sql_safe_updates"), p), MariaDbProfile.Create(0), v).ExecuteAsync(s);
                }
                int LocalString(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.SetLocal("sql_safe_updates", p).WithLocal(false), MySqlProfile.Create(0)).Bind(v).Execute(s);
                }
                int LocalIdentifier(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.SetLocal(Sql.Name("sql_safe_updates"), p).WithLocal(false), MariaDbProfile.Create(0)).Bind(v).Execute(s);
                }
                int Replace(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Set(Sql.Name("sql_safe_updates"), Sql.Literal(0)).WithValue(p), MySqlProfile.Create(0)).Bind(v).Execute(s);
                }
                int Unavailable(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.SetLocal("sql_safe_updates", p), MySqlProfile.Create(0)).Bind(v).Execute(s);
                }
                int Mutable(OrmSession s, ParameterValues v) {
                    var p = Sql.Param("value", SqlTypes.Int32);
                    p = Sql.Param("different", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Set("sql_safe_updates", p), MySqlProfile.Create(0)).Bind(v).Execute(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ExplicitSettings.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var rows = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        var sites = rows.Where(s => s.Site.TerminalSymbolId.Contains("MutationExecutionExtensions.Execute", StringComparison.Ordinal)).ToArray();
        if (sites.Length != 7 || sites[^2].Diagnostic?.Code != "ORMPC009" || sites[^1].Plan is not null)
            throw new Exception("Unreachable SET LOCAL or an overwritten declared parameter unexpectedly compiled. " +
                string.Join(",", sites.Select(s => s.Diagnostic?.Code ?? "compiled")));
        var slot = Sql.Param("value", SqlTypes.Int32);
        var edits = new List<SiteReplacement>();
        foreach (var site in sites.Take(5))
        {
            var plan = site.Plan ?? throw new Exception(site.Site.Root.Syntax + ": " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            var templates = plan.Variants.Single().Templates;
            var available = profiles.Where(p => p.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb).Select(p => p.Name);
            if (!plan.IsNonQuery || plan.ExplicitInputs.Length != 1 || !templates.Keys.ToHashSet().SetEquals(available))
                throw new Exception("The named setting lost its explicit input or produced templates for the wrong profiles.");
            foreach (var (name, actual) in templates)
            {
                var supplied = profiles.Single(p => p.Name == name).Profile;
                var ordinary = SqlRenderer.Render(Sql.Set("sql_safe_updates", slot), supplied);
                if (actual.TemplateId != ordinary.Id || actual.Sql != ordinary.Sql || actual.SessionRequirement != ordinary.SessionRequirement ||
                    actual.Parameters is not [var occurrence] || ordinary.Parameters is not [var expected] ||
                    occurrence with { Slot = expected.Slot } != expected ||
                    plan.BindingBoundaries.Single().Layouts[new(0, name)].OccurrenceTokenMap is not [{ SourceKind: TokenSourceKind.ExplicitParameterInput }])
                    throw new Exception("The named setting lost its slot, session guard or exact ordinary template.");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
            edits.Add(edit);
        }
        try { RewriteVerifier.Apply(compilation, edits); }
        catch (RebindException error) { throw new Exception(error.Diagnostic.ToString(), error); }
    }
}
