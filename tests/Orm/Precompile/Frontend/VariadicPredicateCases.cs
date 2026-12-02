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

internal static class VariadicPredicateCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string methods = """
            using System;
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Variadic
            {
                Condition Zero() => Sql.One().In();
                Condition StaticZero() => FieldOperations.In<int>(Sql.One());
                Condition Fields(Field<int> f) => Sql.One().In(f, f);
                Condition FieldArray(Field<int>[] a) => Sql.One().In(a);
                Condition NullFields() => Sql.One().In((Field<int>[])null);
                Condition FieldCollection() => Sql.One().In([Sql.One()]);
                Condition Raw(int i) => Sql.One().In(i, i);
                Condition Single(int i) => Sql.One().In(i);
                Condition Array(int[] a) => Sql.One().In(a);
                Condition Enumerable(IEnumerable<int> a) => Sql.One().In(a);
                Condition Nullable(int?[] a) => Sql.Literal((int?)3).In(a);
                Condition Reordered(int[] a) => FieldOperations.In<int>(values: a, value: Sql.One());
                Condition NullValues() => Sql.One().In((IEnumerable<int>)null);
                Condition RawCollection() => Sql.One().In([1]);
                Condition AmbiguousNull() => Sql.One().In(null);
                Condition AmbiguousDefault() => Sql.One().In(default);
                Condition AmbiguousEmpty() => Sql.One().In([]);
                int Converted(Func<long> first, Func<Convertible> second, Func<int, int> copy, Func<OrmSession> open) =>
                    Sql.Select(Sql.One()).Where(Sql.Literal(2, SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy))
                        .In<int>(checked((int)first()), second())).FirstOrDefault(open());
                int Range(Func<int> first, Func<int> second, Func<int, int> copy, Func<OrmSession> open) =>
                    Sql.Select(Sql.One()).Where(Sql.Literal(2, SqlTypes.Define<int>(SqlTypes.Int32.Descriptor, copy))
                        .Between(first(), second())).FirstOrDefault(open());
                int Opaque(SqlTypeDescriptor type, Func<int, int> copy, Func<OrmSession> open) =>
                    Sql.Select(Sql.One()).Where(Sql.Literal(2, SqlTypes.Define<int>(type, copy)).In(1, 2)).FirstOrDefault(open());
                internal struct Convertible { public static implicit operator int(Convertible value) => 2; }
            }
            """;
        var text = SourceText.From(methods, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "VariadicPredicates.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        var model = compilation.GetSemanticModel(tree);
        foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().TakeWhile(m => m.Identifier.ValueText != "Converted"))
        {
            var call = method.ExpressionBody!.Expression;
            if (method.Identifier.ValueText.StartsWith("Ambiguous", StringComparison.Ordinal))
            {
                if (model.GetDiagnostics(call.Span).Where(d => d.Severity == DiagnosticSeverity.Error).Single().Id != "CS0121")
                    throw new InvalidDataException("Expected the existing C# ambiguity in " + method.Identifier);
                continue;
            }
            bool fields = method.Identifier.ValueText is "Zero" or "StaticZero" or "Fields" or "FieldArray" or "NullFields" or "FieldCollection";
            const string prefix = "M:Korda.Orm.FieldOperations.In``1(Korda.Orm.Field{``0},";
            string suffix = fields ? "Korda.Orm.Field{``0}[])" : "System.Collections.Generic.IEnumerable{``0})";
            if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol symbol || KnownMethodMatcher.Definition(symbol).GetDocumentationCommentId() != prefix + suffix)
                throw new InvalidDataException("Unexpected membership overload in " + method.Identifier);
        }
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites is not [{ Plan: { } converted }, { Plan: { } range }, { Plan: null, Diagnostic: not null }])
                throw new InvalidDataException("Unexpected membership/range classification: " +
                    string.Join(" | ", sites.Select(site => site.Diagnostic?.Message ?? "Compiled")));
            var group = converted.EvaluationGroups.Single(g => g.Inputs.Any(i => i.ExpandedElementIndex.HasValue));
            var inputs = group.Inputs.Where(i => i.Kind == EvaluationInputKind.RawValue).ToArray();
            if (!inputs.Select(i => i.ExpandedElementIndex).SequenceEqual([0, 1]) ||
                !inputs.Select(i => text.ToString(i.SourceSpan)).SequenceEqual(["checked((int)first())", "second()"]) ||
                !inputs[1].Conversion.IsUserDefined || inputs[1].Conversion.MethodSymbol?.Name != "op_Implicit" ||
                group.PostInputStepOrdinals.Any(step => inputs.Any(input => !converted.EvaluationSteps[step].Dependencies.Contains(input.EvaluationStepOrdinal))) ||
                converted.Captures.Length != 2 || range.Captures.Length != 2)
                throw new InvalidDataException("Expanded inputs must retain their conversions before either snapshot.");
        }
    }
}
