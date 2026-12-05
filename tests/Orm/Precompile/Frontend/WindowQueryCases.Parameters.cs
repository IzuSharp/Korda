using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

internal static partial class WindowQueryCases
{
    private sealed record ExplicitCase(string Expression, Func<SqlProfile, (Expected Template, string[] Inputs)> Ordinary, bool Combined, string? Declarations = null, int? CaptureCount = null);

    private static ExplicitCase Explicit<T>(Func<Param<int>, Param<int?>, Param<string>, Param<long>, Query<T>> query, bool combined = false,
        [CallerArgumentExpression(nameof(query))] string source = "") =>
        new(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), profile =>
        {
            var o = Sql.Param("offset", SqlTypes.Int32);
            var n = Sql.Param("nullable", SqlTypes.NullableInt32);
            var s = Sql.Param("text", SqlTypes.Text);
            var l = Sql.Param("frame", SqlTypes.Int64);
            var names = new Dictionary<SlotId, string> { [o.Id] = "o", [n.Id] = "n", [s.Id] = "s", [l.Id] = "l" };
            var t = SqlRenderer.Render(query(o, n, s, l), profile);
            return (new(t.Id, t.Sql, t.Result, t.AppliedRuleIds, t.Parameters, t.ListParameters), t.Parameters.Select(p => names.GetValueOrDefault(p.Slot, "raw")).ToArray());
        }, combined);

    private static ExplicitCase[] ParameterFixtures() =>
    [
        Explicit((o, n, s, l) => Sql.Select(Sql.FirstValue(Sql.One()).Over(Sql.Window().OrderBy(Sql.One().Asc()).RowsBetween(WindowBound.CurrentRow, WindowBound.Following(l))))),
        Explicit((o, n, s, l) => Sql.Select(Sql.FirstValue(Sql.One()).Over(Sql.Window().OrderBy(Sql.One().Asc()).RowsBetween(WindowBound.Preceding(l), WindowBound.CurrentRow)))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.One(), Sql.One(), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.One(), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.One(), o, Sql.One()).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.One(), o, o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.Literal((int?)3), Sql.One(), n).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.Literal((int?)3), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.Literal((int?)3), o, Sql.Literal((int?)3)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(Sql.Literal((int?)3), o, n).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LagReference(Sql.Literal("s"), Sql.One(), s).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LagReference(Sql.Literal("s"), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LagReference(Sql.Literal("s"), o, Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LagReference(Sql.Literal("s"), o, s).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.One(), Sql.One(), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.One(), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.One(), o, Sql.One()).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.One(), o, o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.Literal((int?)3), Sql.One(), n).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.Literal((int?)3), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.Literal((int?)3), o, Sql.Literal((int?)3)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(Sql.Literal((int?)3), o, n).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LeadReference(Sql.Literal("s"), Sql.One(), s).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LeadReference(Sql.Literal("s"), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LeadReference(Sql.Literal("s"), o, Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.LeadReference(Sql.Literal("s"), o, s).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.NthValue(Sql.One(), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.NthValue(Sql.Literal((int?)3), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.NthValueReference(Sql.Literal("s"), o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Ntile(o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.RatioToReport(o).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(fallback: 27, value: Sql.One(), offset: o).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(fallback: o, value: Sql.One(), offset: 1).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(fallback: (int?)null, value: Sql.Literal((int?)3), offset: o).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lag(fallback: n, value: Sql.Literal((int?)3), offset: 1).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.LagReference(fallback: "replay", value: Sql.Literal("text"), offset: o).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.LagReference(fallback: s, value: Sql.Literal("text"), offset: 1).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(fallback: 27, value: Sql.One(), offset: o).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(fallback: o, value: Sql.One(), offset: 1).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(fallback: (int?)null, value: Sql.Literal((int?)3), offset: o).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.Lead(fallback: n, value: Sql.Literal((int?)3), offset: 1).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.LeadReference(fallback: "replay", value: Sql.Literal("text"), offset: o).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
        Explicit((o, n, s, l) => Sql.Select(Sql.LeadReference(fallback: s, value: Sql.Literal("text"), offset: 1).Over(Sql.Window().OrderBy(Sql.One().Asc()))), combined: true),
    ];

    private static void VerifyExplicitWindows(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
        => VerifyExplicitCases(basis, profiles, ParameterFixtures(), ["window.parameter", "window.mixed"]);

    private static void VerifyExplicitCases(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, ExplicitCase[] fixtures, string[] rules)
    {
        const string windowHandles = """
            var o = Sql.Param("offset", SqlTypes.Int32);
            var n = Sql.Param("nullable", SqlTypes.NullableInt32);
            var s = Sql.Param("text", SqlTypes.Text);
            var l = Sql.Param("frame", SqlTypes.Int64);
            """;
        var catalogue = MethodBindingCatalog.Core;
        var uncovered = catalogue.Bindings.Where(b => rules.Contains(b.ResultRuleId)).Select(b => b.DocumentationId).ToHashSet();
        foreach (var candidate in profiles)
        {
            string factory = candidate.Profile.Family switch {
                DatabaseFamily.PostgreSql => "PostgreSqlProfile.Create()", DatabaseFamily.Sqlite => "SqliteProfile.Create()",
                DatabaseFamily.MySql => "MySqlProfile.Create(0)", _ => "MariaDbProfile.Create(0)" };
            foreach (var batch in fixtures.Chunk(18))
            {
                var methods = batch.Select((f, i) => $$"""
                    object? Site{{i}}(OrmSession session) {
                        {{f.Declarations ?? windowHandles}}
                        return {{(f.Combined ? $"SqlRenderer.RenderAndBind({f.Expression}, {factory}, ParameterValues.Empty)" :
                            $"SqlRenderer.Render({f.Expression}, {factory}).Bind(ParameterValues.Empty)")}}.FirstOrDefault(session);
                    }
                    """);
                var source = SourceText.From("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class ExplicitWindows {" +
                    string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
                var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("ExplicitWindows.cs"));
                var compilation = basis.AddSyntaxTrees(tree);
                var model = compilation.GetSemanticModel(tree);
                var errors = model.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
                if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(e => e.ToString())));
                var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                    SqlPrecompilePolicy.Require, [candidate with { Opportunistic = true }], catalogue.Bindings, catalogue.Matches, default);
                var terminals = sites.Where(s => s.Site.Root is IInvocationOperation call && call.TargetMethod.Name == "FirstOrDefault").ToArray();
                if (terminals.Length != batch.Length) throw new InvalidDataException("The compiler lost an explicit window terminal.");
                var edits = new List<SiteReplacement>();
                foreach (var (site, fixture) in terminals.Zip(batch))
                {
                    (Expected Template, string[] Inputs) expected;
                    try { expected = fixture.Ordinary(candidate.Profile); }
                    catch (KordaOrmException invalid)
                    {
                        if (!site.RejectedProfiles.Any(p => p.Reason == invalid.Operation))
                            throw new InvalidDataException($"{candidate.Name} {fixture.Expression}: {site.Diagnostic}", invalid);
                        continue;
                    }
                    if (site.Plan is not { ExplicitScalar.Window: not null } plan ||
                        !plan.Variants.Single().Templates.TryGetValue(candidate.Name, out var t) || t.Sql != expected.Template.Sql ||
                        t.TemplateId != expected.Template.Id || !t.AppliedRuleIds.SequenceEqual(expected.Template.Rules) ||
                        t.Result is null || !t.Result.Columns.SequenceEqual(expected.Template.Shape.Columns) ||
                        !t.Parameters.Select(p => (p.Name, p.Type, p.Constraint)).SequenceEqual(expected.Template.Parameters.Select(p => (p.Name, p.Type, p.Constraint))))
                        throw new InvalidDataException($"{candidate.Name} {fixture.Expression}: {site.Diagnostic}");
                    var layout = plan.BindingBoundaries.Single().Layouts.Single().Value;
                    if (plan.Captures.Length != (fixture.CaptureCount ?? (fixture.Combined ? 1 : 0)) || plan.BindingBoundaries.Single().Kind !=
                        (fixture.Combined ? BindingBoundaryKind.ExplicitRenderAndBind : BindingBoundaryKind.ExplicitBind))
                        throw new InvalidDataException("The window lost its capture or explicit binding boundary.");
                    if (!layout.OccurrenceTokenMap.Select(p => p.SourceKind == TokenSourceKind.CaptureSlot ? "raw" :
                        ((ILocalReferenceOperation)plan.ExplicitInputs[p.SourceId].HandleOperation).Local.Name)
                        .SequenceEqual(expected.Inputs)) throw new InvalidDataException("Window physical occurrences lost their explicit inputs.");
                    foreach (var syntax in plan.Site.Root.Syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
                        if (model.GetSymbolInfo(syntax).Symbol is IMethodSymbol method)
                            uncovered.Remove((method.ReducedFrom ?? method).OriginalDefinition.GetDocumentationCommentId()!);
                    if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure)) throw new InvalidDataException(failure);
                    edits.Add(replacement);
                }
                RewriteVerifier.Apply(compilation, edits);
            }
        }
        if (uncovered.Count != 0) throw new InvalidDataException("Explicit window methods lack executable examples: " + string.Join(", ", uncovered.Order()));
    }
}
