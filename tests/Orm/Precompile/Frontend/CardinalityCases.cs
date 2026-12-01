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
            using System.Threading;
            using System.Threading.Tasks;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Queries
            {
                int FirstOr(OrmSession session, int n) => Sql.Select(Sql.Value(n, SqlTypes.Int32)).FirstOrDefault(session);
                int One(OrmSession session, int n) => QueryExecutionExtensions.Single(session: session, query: Sql.Select(Sql.Value(n, SqlTypes.Int32)));
                int OneOr(OrmSession session) => Sql.Select(Sql.One()).SingleOrDefault(session);
                Task<int> FirstAsync(OrmSession s, CancellationToken ct) => Sql.Select(Sql.One()).FirstAsync(s, ct);
                Task<int> FirstOrAsync(OrmSession s) => Sql.Select(Sql.One()).FirstOrDefaultAsync(s);
                Task<long> SingleAsync(OrmSession s, CancellationToken ct, int n) => QueryExecutionExtensions.SingleAsync(
                    cancellationToken: ct, query: Sql.Select(Sql.Value(n).Add(Sql.One())), session: s);
                Task<long> SingleOrAsync(OrmSession s, int n) => Sql.Select(Sql.Value(n).Add(1)).SingleOrDefaultAsync(s);
                Task<int> BoundAsync(BoundCommand<int> cmd, OrmSession s) => cmd.SingleAsync(s);
                int Owned(BoundCommand<int> cmd, OrmSession session) => cmd.SingleOrDefault(session);
                string UnknownSource(Query<string> opaque, OrmSession s) => opaque.First(s);
                Task<string> TextRow(OrmSession s) => Sql.Select(Sql.Value("text")).FirstAsync(s);
                Task<System.Guid> UuidRow(OrmSession s) => Sql.Select(Sql.Value(System.Guid.Empty)).FirstAsync(s);
                Task<System.TimeSpan> UnsupportedRow(OrmSession s) => Sql.Select(Sql.Value(System.TimeSpan.Zero)).FirstAsync(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Cardinality.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        var names = new[] { "FirstOrDefault", "Single", "SingleOrDefault" };
        if (sites.Length != 13 || sites.Skip(7).Take(2).Any(s => s is not { Plan: null, Diagnostic.Code: "ORMPC003" }))
            throw new InvalidOperationException("A caller-owned bound command must report an unproved origin without producing a plan.");
        if (sites[9].Diagnostic?.Code != "ORMPC003" || sites[10].Plan is null || sites[11].Plan is null || sites[12].Diagnostic?.Code != "ORMPC012")
            throw new InvalidOperationException("The original source ownership or missing row recipe was misclassified.");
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
        string[] asyncNames = ["FirstAsync", "FirstOrDefaultAsync", "SingleAsync", "SingleOrDefaultAsync"];
        foreach (var (site, name) in sites.Skip(3).Take(4).Zip(asyncNames))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(site.Diagnostic?.Message);
            if (site.Site.ResultSymbol is not INamedTypeSymbol { TypeArguments: [var row] } ||
                plan.ResultMappingId != Korda.Orm.Compiler.Metadata.ClrIdentityBuilder.FromSymbol(row, compilation).CanonicalName ||
                plan.CaptureReplayPlan?.MethodIdentity !=
                    $"M:Korda.Orm.Execution.QueryExecutionExtensions.{name}``1(Korda.Orm.Query{{``0}},Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)" ||
                plan.BindingBoundaries.Single().Operation.ResultType.ToDisplayString() != site.Site.ResultSymbol.ToDisplayString() ||
                plan.Variants.Single().Templates.Count != profiles.Length)
                throw new InvalidOperationException("Async expression type, row identity or exact dispatch was lost.");
        }
        var named = sites[5].Plan!;
        var arguments = named.EvaluationSteps.Where(s => s.Kind == EvaluationStepKind.TerminalArgument);
        if (!arguments.Select(s => text.ToString(s.SourceSpan)).SequenceEqual(["ct", "s"]) ||
            named.EvaluationSteps[0].Kind != EvaluationStepKind.TerminalArgument ||
            !named.BindingBoundaries.Single().Operation.ParameterOrdinals.SequenceEqual([2, 0, 1]) ||
            sites[4].Plan!.EvaluationSteps.Count(s => s.Kind == EvaluationStepKind.TerminalArgument) != 1)
            throw new InvalidOperationException("The omitted token or named terminal argument order was changed.");
        if (sites[1].Plan!.EvaluationSteps[0].Kind != EvaluationStepKind.TerminalArgument)
            throw new InvalidOperationException("A static terminal reordered its named session before the capture.");
    }
}
