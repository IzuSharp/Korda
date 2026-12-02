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

internal static class ReusableTemplateCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Application {
                int[] Two(Func<int> profile, Func<int> value, Func<OrmSession> open) {
                    var p = Sql.Param("p", SqlTypes.Int32);
                    var template = SqlRenderer.Render(Sql.Select(Sql.Value(p)), SqliteProfile.Create(profile()));
                    var a = template.Bind(ParameterValues.Empty.With(p, value())).First(open());
                    var b = template.Bind(ParameterValues.Empty.With(p, value())).Single(open());
                    return [a,b];
                }
                int Reused(BoundCommand<int> first, OrmSession s) {
                    var alias = first;
                    return first.First(s) + alias.Single(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ReusableTemplate.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites is not [{ Plan: { } first }, { Plan: { } second }, { Diagnostic.Code: "ORMPC003" }, { Diagnostic.Code: "ORMPC003" }] ||
                first.ExplicitScalar?.Retained is not { FirstUse: true } || second.ExplicitScalar?.Retained is not { FirstUse: false } ||
                first.BindingBoundaries.Single().TerminalSiteId == second.BindingBoundaries.Single().TerminalSiteId ||
                second.EvaluationSteps.Any(step => step.SourceSpan == second.ExplicitScalar.Profile.Syntax.Span))
                throw new Exception("Independent binds or escaped invocation ownership changed: " +
                    string.Join(", ", sites.Select(s => s.Site.Root.Syntax + " " + (s.Diagnostic?.Code ?? "compiled"))));
            var edits = new List<SiteReplacement>();
            foreach (var candidate in new[] { first, second })
            {
                if (!CompiledSiteEmitter.TryEmit(compilation, candidate, out var edit, out var failure)) throw new Exception(failure);
                edits.Add(edit);
            }
            try { RewriteVerifier.Apply(compilation, edits); }
            catch (RebindException e) { throw new Exception(e.Diagnostic.ToString(), e); }
        }
    }
}
