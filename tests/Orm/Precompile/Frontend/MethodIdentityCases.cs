using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class MethodIdentityCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App
            {
                int Reduced(Func<int> MarkA, Func<int> MarkB, OrmSession s) =>
                    Sql.Select(Sql.One()).Where(Sql.Value(MarkA()).Eq<int>(Sql.Value(MarkB()))).First(s);
                int Named(Func<int> MarkA, Func<int> MarkB, OrmSession s) =>
                    QueryExecutionExtensions.First<int>(query: Sql.Select(Sql.One()).Where(
                        FieldOperations.Eq<int>(right: Sql.Value(MarkB()), left: Sql.Value(MarkA()))), session: s);
                int Wider(long n, OrmSession s) =>
                    Sql.Select(Sql.One()).Where(Sql.Value(n).Eq<long>(Sql.Value(n))).First(s);
                int Raw(int n, OrmSession s) => Sql.Select(Sql.One()).Where(Sql.One().Eq(n)).First(s);
                object Other(Foreign q, OrmSession s) => q.Select(Sql.One()).Where(Sql.True()).ToListAsync(s);
                int OtherReceiver(OrmSession s) => Foreign.Query(Sql.One()).First(s);
            }
            class Foreign
            {
                public Foreign Select(Field<int> field) => this;
                public Foreign Where(Condition condition) => this;
                public object ToListAsync(OrmSession session) => this;
                public static Query<int> Query(Field<int> field) => Sql.Select(field);
            }
            namespace Alternative
            {
                public static class Extensions
                {
                    public static T First<T>(this Query<T> query, OrmSession s) => throw new NotSupportedException();
                }
            }
            namespace Both
            {
                using Alternative;
                using Korda.Orm.Execution;
                class Example
                {
                    int Ambiguous(OrmSession s) => Sql.Select(Sql.One()).First(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "MethodIdentity.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors is not [{ Id: "CS0121" } error] || text.ToString(error.Location.SourceSpan) != "First")
            throw new InvalidOperationException("Expected the original C# overload ambiguity at First: " + string.Join("\n", errors.AsEnumerable()));

        var model = compilation.GetSemanticModel(tree);
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            var methods = sites.Select(s => s.Site.Root.Syntax.FirstAncestorOrSelf<MethodDeclarationSyntax>()!.Identifier.ValueText);
            if (!methods.SequenceEqual(["Reduced", "Named", "Wider", "Raw", "OtherReceiver"]) ||
                sites[^1] is not { Plan: null, Diagnostic.Code: "ORMPC003" })
                throw new InvalidOperationException("Foreign or ambiguous invocations must not be claimed as rewritable Korda calls.");

            var plans = sites.Take(4).Select(s => s.Plan ?? throw new InvalidOperationException(s.Diagnostic?.Message)).ToArray();
            var comparisons = plans.Select(p => p.ScalarExpression!.Operands[1]).ToArray();
            var fieldBinding = comparisons[0].Binding;
            if (comparisons.Take(3).Any(e => e.Binding != fieldBinding) ||
                comparisons[3].Binding.DocumentationId == fieldBinding.DocumentationId ||
                comparisons[3].Binding.OperationId != fieldBinding.OperationId ||
                !comparisons.Select(e => e.Invocation.TargetMethod.TypeArguments.Single().SpecialType)
                    .SequenceEqual([SpecialType.System_Int32, SpecialType.System_Int32, SpecialType.System_Int64, SpecialType.System_Int32]))
                throw new InvalidOperationException("Generic construction or resolution of the field and raw-value overload was lost.");
            if (model.GetSymbolInfo(comparisons[0].Invocation.Syntax).Symbol is not IMethodSymbol { MethodKind: MethodKind.ReducedExtension } ||
                model.GetSymbolInfo(comparisons[1].Invocation.Syntax).Symbol is not IMethodSymbol { IsStatic: true, ReducedFrom: null })
                throw new InvalidOperationException("The test must exercise both Roslyn extension spellings.");

            for (int i = 0; i < 2; i++)
            {
                var plan = plans[i];
                string[] expectedReads = i == 0 ? ["MarkA()", "MarkB()"] : ["MarkB()", "MarkA()"];
                int[] ordinals = i == 0 ? [0, 1] : [1, 0];
                var args = comparisons[i].Invocation.Arguments;
                var reads = plan.EvaluationGroups.SelectMany(g => g.Inputs)
                    .Where(input => input.Kind == EvaluationInputKind.RawValue)
                    .OrderBy(input => input.EvaluationStepOrdinal).Select(input => text.ToString(input.SourceSpan));
                if (!reads.SequenceEqual(expectedReads) || !args.Select(a => a.Parameter!.Ordinal).SequenceEqual(ordinals))
                    throw new InvalidOperationException("The source reads or their declared parameter ordinals changed.");
                foreach (var profile in profiles)
                {
                    var template = plan.Variants.Single().Templates[profile.Name];
                    var reducedTemplate = plans[0].Variants.Single().Templates[profile.Name];
                    var layout = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)];
                    if (template.TemplateId != reducedTemplate.TemplateId || template.Sql != reducedTemplate.Sql ||
                        !layout.OccurrenceTokenMap.Select(o => o.SourceId).SequenceEqual(ordinals))
                        throw new InvalidOperationException("Equivalent method spellings must preserve SQL and bind left/right independently of source order.");
                }
            }
        }
    }
}
