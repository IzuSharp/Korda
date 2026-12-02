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

internal static class ReboundQueryCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string program = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class Rebinding {
                static int Last(Func<int> first, Func<int> second, Func<int> third, Func<OrmSession> session) {
                    Query<int> q = Sql.Select(Sql.Value(first()));
                    q = Sql.Select(Sql.Value(second()));
                    q = Sql.Select(Sql.Value(third()));
                    return q.Single(session());
                }
                static int Escaped(Func<int> first, Func<int> last, OrmSession session, Action<Query<int>> expose) {
                    var q = Sql.Select(Sql.Value(first())); expose(q); q = Sql.Select(Sql.Value(last())); return q.Single(session);
                }
            }
            """;
        var text = SourceText.From(program, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ReboundQuery.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites is not [{ Plan: { Variants: [var variant], CaptureReplayPlan: { } replay, BindingBoundaries: [var bind] } plan }, { Diagnostic.Code: "ORMPC003" }] ||
            !plan.Captures.Select(s => s.Expression.Syntax.ToString()).SequenceEqual(["first()", "second()", "third()"]) ||
            variant.UsedCaptureOrdinals is not [2] || replay.FrozenCaptures is not [{ SourceId: 2 }] ||
            bind.Layouts.Values.Any(layout => layout.OccurrenceTokenMap is not [{ SourceId: 2 }]))
            throw new InvalidOperationException("A replaced source capture was lost or reached the final binder. " + string.Join(" | ", sites.Select(s => s.Diagnostic?.ToString() ?? "compiled")));
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new InvalidOperationException(reason);
        RewriteVerifier.Apply(compilation, [replacement]);
    }
}
