using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ConditionalProjectionCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Conditions
            {
                int Structural(bool flag, OrmSession s) => QueryExecutionExtensions.First(session: s,
                    query: Sql.Select(flag ? Sql.Zero() : Sql.Two()));
                int Value(bool flag, OrmSession s) => Sql.Select(Sql.Value(flag ? throw new System.Exception() : 3)).First(s);
                int Unknown(bool flag, int value, OrmSession s) => Sql.Select(flag ? Sql.One() : Sql.Value(value)).First(s);
            }
            """;
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "Conditional.cs");
        var catalog = MethodBindingCatalog.Core;
        var compilation = basis.AddSyntaxTrees(tree);
        var checksum = Convert.ToHexStringLower(text.GetChecksum().AsSpan());
        ImmutableArray<FrontendSite> Analyze(int limit) => FluentFrontend.Analyze(compilation, tree, tree.FilePath, checksum,
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default, maxVariants: limit);
        var sites = Analyze(2);
        if (sites is not [{ Plan: { } plan }, { Plan.Variants.Length: 1 }, { Plan: null, Diagnostic.Code: "ORMPC012" }] ||
            plan.Conditional is not { SelectorStep: 1 } choice || plan.Variants.Length != 2 ||
            !plan.EvaluationSteps.Select(s => s.Kind).SequenceEqual([EvaluationStepKind.TerminalArgument,
                EvaluationStepKind.Selector, EvaluationStepKind.Binding]) || Analyze(1)[0].Diagnostic?.Code != "ORMPC010")
            throw new InvalidOperationException("The bound, selector position or single-variant conditional value changed.");
        foreach (var variant in plan.Variants)
        {
            if (variant.SelectorPath is not [var step] || step != new SelectorDecision(choice.SelectorStep, variant.VariantIndex))
                throw new InvalidOperationException("The selected arm lost its stable selector step.");
            foreach (var profile in profiles)
            {
                var expected = SqlRenderer.Render(Sql.Select(variant.VariantIndex == 0 ? Sql.Zero() : Sql.Two()), profile.Profile);
                var template = variant.Templates[profile.Name];
                if (template.Sql != expected.Sql || template.TemplateId != expected.Id ||
                    !plan.BindingBoundaries.Single().Layouts[new(variant.VariantIndex, profile.Name)].OccurrenceTokenMap.IsEmpty)
                    throw new InvalidOperationException($"Incorrect conditional variant on {profile.Name}.");
            }
        }
    }
}
