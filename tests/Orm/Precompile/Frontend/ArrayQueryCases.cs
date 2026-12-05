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

internal static partial class ArrayQueryCases
{
    private sealed record ArrayCase(string Source, Func<SqlProfile, Rendered> Render);
    private sealed record Rendered(TemplateId Id, string Sql, ResultShape Shape, ImmutableArray<ParameterOccurrence> Parameters)
    {
        internal ImmutableArray<ListParameterShape> Lists { get; init; } = [];
    }

    private static SqlArrayType<SqlArray<int>, int> Integers => Sql.ArrayType(SqlTypes.Int32);
    private static SqlArrayType<SqlArray<string?>, string?> Strings => Sql.ArrayType(SqlTypes.NullableText);
    private static Field<SqlArray<int>> Numbers => Sql.Array(Integers, Sql.One(), Sql.Two());
    private static Field<SqlArray<string?>> Words => Sql.StringToArray(Strings, Sql.Literal("a,b"), Sql.Literal(","));

    private static string Expand(string expression) => expression
        .Replace(nameof(Numbers), "Sql.Array(Integers, Sql.One(), Sql.Two())", StringComparison.Ordinal)
        .Replace(nameof(Words), "Sql.StringToArray(Strings, Sql.Literal(\"a,b\"), Sql.Literal(\",\"))", StringComparison.Ordinal)
        .Replace(nameof(Integers), "Sql.ArrayType(SqlTypes.Int32)", StringComparison.Ordinal)
        .Replace(nameof(Strings), "Sql.ArrayType(SqlTypes.NullableText)", StringComparison.Ordinal);

    private static ArrayCase Case<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "") =>
        new(Expand(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim()), profile =>
        {
            var rendered = SqlRenderer.Render(query(), profile);
            return new(rendered.Id, rendered.Sql, rendered.Result, rendered.Parameters);
        });

    private static IEnumerable<ArrayCase> Functions() =>
    [
        Case(() => Sql.Select(Sql.ArrayLength(Integers, Sql.Array(Integers)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.Array(Integers, (IEnumerable<Field<int>>)[Sql.One(), Sql.Two()])))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayCat(Integers, Numbers, Numbers)))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.ArrayFill(Integers, Sql.One(), Sql.Two(), Sql.Zero()), Sql.One(), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.ArrayFill(Integers, Sql.One(), Sql.Array(Integers, Sql.Two())), Sql.Two(), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, Numbers, Sql.Literal(",")))),
        Case(() => Sql.Select(Sql.ArrayGet(Strings, Words, Sql.One(), SqlTypes.NullableText))),
        Case(() => Sql.Select(Sql.ArrayLength(SqlTypes.Int16.Array(), Sql.Array(SqlTypes.Int16.Array(), Sql.Literal((short)12))))),
    ];

    private static IEnumerable<(int, int, string, SqlTypeDescriptor, ParameterValueConstraint, int)> Occurrences(ImmutableArray<ParameterOccurrence> occurrences)
    {
        var slots = occurrences.Select(p => p.Slot).Distinct().OrderBy(id => id.Value).ToArray();
        return occurrences.Select(p => (p.Ordinal, p.ElementIndex, p.Name, p.Type, p.Constraint, Array.IndexOf(slots, p.Slot)));
    }

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        Boundaries(basis, profiles);
        LambdaBoundaries(basis, profiles);
        ShapeBoundaries(basis, profiles);
        VerifyCases(basis, profiles, ModelCases().Concat(Functions()).Concat(LambdaCases()).Concat(RawCases()).Concat(ShapeCases()),
            ["array.closed", "array.closed-lambda", "array.captured"], "Arrays", ", SqlArray<int> RuntimeArray, int RuntimeElement, string RuntimeText");
    }

    private static void VerifyCases(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, IEnumerable<ArrayCase> examples,
        string[] resultRules, string fixtureName, string arguments = "", IReadOnlyDictionary<ArrayCase, string[]>? receiverRoutes = null, string declarations = "")
    {
        var catalog = MethodBindingCatalog.Core;
        var uncovered = catalog.Bindings.Where(b => resultRules.Contains(b.ResultRuleId)).Select(b => b.DocumentationId).ToHashSet();
        foreach (var cases in examples.Chunk(16))
        {
            var methods = cases.Select((example, i) => $"object? M{i}(OrmSession s{arguments}) {{ {declarations} return {example.Source}.FirstOrDefault(s); }}");
            var text = SourceText.From("#nullable enable\nusing System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution; class Test {" +
                string.Join("\n", methods) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath(fixtureName + ".cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var model = compilation.GetSemanticModel(tree);
            var errors = model.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != cases.Length) throw new InvalidDataException($"Lost a {fixtureName} call site.");
            var replacements = new List<SiteReplacement>();
            foreach (var (site, fixture) in sites.Zip(cases))
            {
                if (site.Plan is not { } plan) throw new InvalidDataException($"{fixture.Source}: {site.Diagnostic}");
                if (receiverRoutes is not null && plan.StructuralQuery?.ReceiverOperations.Values.ToHashSet().SetEquals(receiverRoutes[fixture]) != true)
                    throw new InvalidDataException($"The bound model receiver changed for {fixture.Source}.");
                foreach (var profile in profiles)
                {
                    Rendered expected;
                    try { expected = fixture.Render(profile.Profile); }
                    catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                    {
                        if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == e.Operation))
                            throw new InvalidDataException($"{profile.Name}: {fixture.Source} lost rejection {e.Operation}.");
                        continue;
                    }
                    if (!plan.Variants.Single().Templates.TryGetValue(profile.Name, out var actual) ||
                        actual.Sql != expected.Sql || actual.TemplateId != expected.Id || actual.Result is null ||
                        !actual.Result.Columns.SequenceEqual(expected.Shape.Columns) || !actual.Result.Members.SequenceEqual(expected.Shape.Members) ||
                        !actual.ListParameters.Select(l => (l.ElementType, l.Count)).SequenceEqual(expected.Lists.Select(l => (l.ElementType, l.Count))) ||
                        !Occurrences(actual.Parameters).SequenceEqual(Occurrences(expected.Parameters))) throw new InvalidDataException($"{profile.Name}: {fixture.Source}");
                    FamilyRenderParity.Check(plan, actual, expected.Id, expected.Sql, expected.Shape, expected.Parameters, expected.Lists);
                }
                foreach (var call in site.Site.Root.Syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol method)
                        uncovered.Remove((method.ReducedFrom ?? method).OriginalDefinition.GetDocumentationCommentId()!);
                foreach (var member in site.Site.Root.Syntax.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
                    if (model.GetSymbolInfo(member).Symbol is IPropertySymbol { GetMethod: { } getter })
                        uncovered.Remove(getter.OriginalDefinition.GetDocumentationCommentId()!);
                foreach (var index in site.Site.Root.Syntax.DescendantNodes().OfType<ElementAccessExpressionSyntax>())
                    if (model.GetSymbolInfo(index).Symbol is IPropertySymbol { GetMethod: { } indexer })
                        uncovered.Remove(indexer.OriginalDefinition.GetDocumentationCommentId()!);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure)) throw new InvalidDataException(failure);
                replacements.Add(replacement);
            }
            RewriteVerifier.Apply(compilation, replacements);
        }
        if (uncovered.Count != 0) throw new InvalidDataException($"Unexercised {fixtureName} declarations: " + string.Join(", ", uncovered.Order()));
    }
}
