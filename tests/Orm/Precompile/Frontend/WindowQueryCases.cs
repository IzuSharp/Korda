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
using Microsoft.CodeAnalysis.Text;

internal static partial class WindowQueryCases
{
    private sealed record Expected(TemplateId Id, string Sql, ResultShape Shape, ImmutableArray<string> Rules,
        ImmutableArray<ParameterOccurrence> Parameters, ImmutableArray<ListParameterShape> Lists);
    private sealed record Fixture(string Expression, Func<SqlProfile, Expected> Ordinary);

    private static Fixture Case<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "") =>
        new(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), profile =>
        {
            var template = SqlRenderer.Render(query(), profile);
            return new(template.Id, template.Sql, template.Result, template.AppliedRuleIds, template.Parameters, template.ListParameters);
        });

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyBoundaries(basis, profiles);
        VerifyExplicitWindows(basis, profiles);
        var catalog = MethodBindingCatalog.Core;
        var uncovered = catalog.Bindings.Where(b => b.ResultRuleId is "window.closed" or "window.captured").Select(b => b.DocumentationId).ToHashSet();
        foreach (var batch in Fixtures().Concat(CapturedFixtures()).Chunk(18))
        {
            var methods = batch.Select((f, i) => $"object? Site{i}(OrmSession session) => {f.Expression}.FirstOrDefault(session);");
            var source = SourceText.From("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class Windows {" +
                string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("Windows.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var model = compilation.GetSemanticModel(tree);
            var errors = model.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(e => e.ToString())));
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != batch.Length) throw new InvalidDataException("The compiler lost a window terminal.");
            var edits = new List<SiteReplacement>();
            foreach (var (site, fixture) in sites.Zip(batch))
            {
                int available = 0;
                foreach (var profile in profiles)
                {
                    Expected expected;
                    try { expected = fixture.Ordinary(profile.Profile); }
                    catch (KordaOrmException e)
                    {
                        if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == e.Operation))
                            throw new InvalidDataException($"{profile.Name} {fixture.Expression}: {site.Diagnostic} / {e.Code} {e.Operation}", e);
                        continue;
                    }
                    if (site.Plan is not { } plan || !plan.Variants.Single().Templates.TryGetValue(profile.Name, out var actual) ||
                        actual.TemplateId != expected.Id || actual.Sql != expected.Sql ||
                        !Occurrences(actual.Parameters).SequenceEqual(Occurrences(expected.Parameters)) ||
                        !actual.AppliedRuleIds.SequenceEqual(expected.Rules) || actual.Result is null ||
                        !actual.Result.Columns.SequenceEqual(expected.Shape.Columns) || !actual.Result.Members.SequenceEqual(expected.Shape.Members))
                        throw new InvalidDataException($"{profile.Name} {fixture.Expression}: {site.Diagnostic}");
                    FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Shape, expected.Parameters, expected.Lists);
                    available++;
                }
                if (available == 0) throw new InvalidDataException("Window has no accepted profile: " + fixture.Expression);
                foreach (var call in site.Site.Root.Syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol method)
                        uncovered.Remove((method.ReducedFrom ?? method).OriginalDefinition.GetDocumentationCommentId()!);
                foreach (var member in site.Site.Root.Syntax.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
                    if (model.GetSymbolInfo(member).Symbol is IPropertySymbol { GetMethod: { } getter })
                        uncovered.Remove(getter.OriginalDefinition.GetDocumentationCommentId()!);
                if (!CompiledSiteEmitter.TryEmit(compilation, site.Plan!, out var replacement, out var failure)) throw new InvalidDataException(failure);
                edits.Add(replacement);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
        if (uncovered.Count != 0) throw new InvalidDataException("Missing positive window signatures: " + string.Join(", ", uncovered.Order()));
    }

    private static IEnumerable<(string Name, int Ordinal, SqlTypeDescriptor Type, long Source)> Occurrences(ImmutableArray<ParameterOccurrence> values)
    {
        if (values.IsEmpty) yield break;
        long first = values.Min(p => p.Slot.Value);
        foreach (var occurrence in values) yield return (occurrence.Name, occurrence.Ordinal, occurrence.Type, occurrence.Slot.Value - first);
    }

    private static void VerifyBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class WindowBoundaries {
                long Unproved(OrmSession session, Func<WindowSpec> read) => Sql.Select(Sql.RowNumber().Over(read())).First(session);
                long Invalid(OrmSession session) => Sql.Select(Sql.RowNumber().Over(Sql.Window().Rows(WindowBound.CurrentRow))).First(session);
            }
            """;
        var source = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("WindowBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        string invalid;
        try
        {
            _ = Sql.RowNumber().Over(Sql.Window().Rows(WindowBound.CurrentRow));
            throw new InvalidDataException("An explicit frame on ROW_NUMBER was accepted.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-QUERY-004") { invalid = e.Message; }
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(source.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites is not [{ Plan: null, Diagnostic.Code: "ORMPC004" }, { Plan: null, Diagnostic.Code: "ORMPC008" }] ||
                sites[1].Diagnostic!.Message != invalid) throw new InvalidDataException($"Unproved and invalid windows lost their distinct diagnostics under {policy}.");
        }
    }
}
