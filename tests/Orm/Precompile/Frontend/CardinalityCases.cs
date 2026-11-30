using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

internal static class CardinalityCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Queries
            {
                int FirstOr(OrmSession session, int n) => Sql.Select(Sql.Value(n, SqlTypes.Int32)).FirstOrDefault(session);
                int One(OrmSession session, int n) => QueryExecutionExtensions.Single(session: session, query: Sql.Select(Sql.Value(n, SqlTypes.Int32)));
                int OneOr(OrmSession session) => Sql.Select(Sql.One()).SingleOrDefault(session);
                int Owned(BoundCommand<int> cmd, OrmSession session) => cmd.SingleOrDefault(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Cardinality.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        var names = new[] { "FirstOrDefault", "Single", "SingleOrDefault" };
        if (sites.Length != 4 || sites[3] is not { Plan: null, Diagnostic.Code: "ORMPC002" })
            throw new InvalidOperationException("An independently bound command was admitted as a query terminal.");
        foreach (var (site, name) in sites.Take(3).Zip(names))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            if (((IInvocationOperation)site.Site.Root).TargetMethod.Name != name ||
                plan.CaptureReplayPlan?.MethodIdentity !=
                    $"M:Korda.Orm.Execution.QueryExecutionExtensions.{name}``1(Korda.Orm.Query{{``0}},Korda.Orm.Execution.OrmSession)" ||
                plan.Variants.Single().Templates.Count != profiles.Length ||
                plan.BindingBoundaries is not [{ Kind: BindingBoundaryKind.TerminalInternalBind }])
                throw new InvalidOperationException("The selected terminal identity, binding or profiles were lost.");
        }
        if (sites[1].Plan!.EvaluationSteps[0].Kind != EvaluationStepKind.TerminalArgument)
            throw new InvalidOperationException("A static terminal reordered its named session before the capture.");
    }
}
