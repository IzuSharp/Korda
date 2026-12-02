using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class StructuralJoinCases
{
    internal static void VerifySubqueries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Literal(2)).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Literal(2), Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Select(Sql.Literal(2))).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Select(Sql.Literal(2)), Sql.Select(Sql.Literal(7))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(Sql.Literal(2)).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(Sql.Literal(2), Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(Sql.Select(Sql.Literal(2))).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(Sql.Select(Sql.Literal(2)), Sql.Select(Sql.Literal(7))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.Le, Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.Le, Sql.Select(Sql.Literal(7))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).In(Sql.Select(Sql.Literal(2))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).IsDistinctFrom(Sql.Any(Sql.Select(Sql.Literal(6)))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).IsDistinctFrom(Sql.Select(Sql.Literal(2))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).IsNotDistinctFrom(Sql.Any(Sql.Select(Sql.Literal(6)))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).IsNotDistinctFrom(Sql.Select(Sql.Literal(2))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetween(Sql.Literal(2)).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetween(Sql.Literal(2), Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetween(Sql.Select(Sql.Literal(2))).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetween(Sql.Select(Sql.Literal(2)), Sql.Select(Sql.Literal(7))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(Sql.Literal(2)).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(Sql.Literal(2), Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(Sql.Select(Sql.Literal(2))).And(Sql.Literal(7)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(Sql.Select(Sql.Literal(2)), Sql.Select(Sql.Literal(7))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).NotIn(Sql.Select(Sql.Literal(2))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Select(Sql.Literal(2))).And(Sql.Literal(2)))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Select(Sql.Literal(2))).And(Sql.Select(Sql.Literal(2))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.Lt, Sql.Any(Sql.Select(Sql.Literal(7)))))),
            Case((left, right) => Sql.Select(Sql.One()).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.IsDistinctFrom, Sql.All(Sql.Select(Sql.Literal(7)))))),
        ], "subquery.closed-comparison");
        VerifyCases(basis, profiles, [
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Scalar(Sql.Select(Sql.One()).Where(Sql.False())).IsNull())),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.Scalar<int>(Sql.Select(Sql.Literal((int?)null))).IsNull())),
            Case((left, right) => Sql.Select(Sql.Literal(41)).Where(Sql.ScalarReference(Sql.Select(Sql.Literal("present"))).IsNull())),
        ], "subquery.scalar-field");

        const string source = """
            using System;
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class Inputs {
                public static List<int> Raw0(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Between(get(2)).And(Sql.Literal(7))).ToList(s);
                public static List<int> Raw1(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Between(get(2), get(7))).ToList(s);
                public static List<int> Raw2(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(get(2)).And(Sql.Literal(7))).ToList(s);
                public static List<int> Raw3(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(get(2), get(7))).ToList(s);
                public static List<int> Raw4(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.Gt, get(7))).ToList(s);
                public static List<int> Raw5(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).IsDistinctFrom(get(2))).ToList(s);
                public static List<int> Raw6(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).IsNotDistinctFrom(get(2))).ToList(s);
                public static List<int> Raw7(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetween(get(2)).And(Sql.Literal(7))).ToList(s);
                public static List<int> Raw8(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetween(get(2), get(7))).ToList(s);
                public static List<int> Raw9(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(get(2)).And(Sql.Literal(7))).ToList(s);
                public static List<int> Raw10(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(get(2), get(7))).ToList(s);
                public static List<int> Raw11(OrmSession s, Func<int,int> get) => Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Literal(2)).And(get(7))).ToList(s);
                public static List<int> Reversed(OrmSession s, Func<int,int> get) =>
                Sql.Select(Sql.Literal(41)).Where(ExtendedRelationalOperations.Between(upper: get(7), left: Sql.Select(Sql.Literal(4)), lower: get(2))).ToList(s);
                static List<int> Unknown(OrmSession s, Query<int> query) =>
                    Sql.Select(Sql.One()).Where(query.Between(2, 7)).ToList(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("SubqueryInputs.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        int[] captures = [1, 2, 1, 2, 1, 1, 1, 1, 2, 1, 2, 1, 2];
        if (sites.Length != captures.Length + 1 || sites[^1].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("The unknown scalar query must remain unproved: " + sites[^1].Diagnostic);
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < captures.Length; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidDataException($"Scalar subquery input {i}: {site.Diagnostic}");
            if (plan.Captures.Length != captures[i] || plan.Variants.Single().Templates.Values.Any(t => t.Parameters.Length != captures[i]))
                throw new InvalidDataException($"Incorrect scalar subquery parameter count at {i}.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
        VerifySubqueryRecords(basis, profiles);
    }

    private static void VerifySubqueryRecords(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System.Collections.Generic;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class RecordQueries {
                public static List<int> Rec0(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Between(first).And(Sql.Literal(9))).ToList(s);
                }
                public static List<int> Rec1(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Between(first, second)).ToList(s);
                }
                public static List<int> Rec2(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(first).And(Sql.Literal(9))).ToList(s);
                }
                public static List<int> Rec3(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).BetweenSymmetric(first, second)).ToList(s);
                }
                public static List<int> Rec4(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.Gt, first)).ToList(s);
                }
                public static List<int> Rec5(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).In(new[] { first, second })).ToList(s);
                }
                public static List<int> Rec6(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).IsDistinctFrom(first)).ToList(s);
                }
                public static List<int> Rec7(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).IsNotDistinctFrom(first)).ToList(s);
                }
                public static List<int> Rec8(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetween(first).And(Sql.Literal(9))).ToList(s);
                }
                public static List<int> Rec9(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetween(first, second)).ToList(s);
                }
                public static List<int> Rec10(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(first).And(Sql.Literal(9))).ToList(s);
                }
                public static List<int> Rec11(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotBetweenSymmetric(first, second)).ToList(s);
                }
                public static List<int> Rec12(OrmSession s) {
                    var first = Sql.SelectDynamic(Sql.Literal(2)).First(s);
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).NotIn(new[] { first, second })).ToList(s);
                }
                public static List<int> Rec13(OrmSession s) {
                    var second = Sql.SelectDynamic(Sql.Literal(7)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Between(Sql.Literal(1)).And(second)).ToList(s);
                }
                public static List<int> Empty(OrmSession s) =>
                    Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.One()).NotIn(new DynamicRecord[0])).ToList(s);
                public static List<int> Match(OrmSession s) {
                    var a = Sql.SelectDynamic(Sql.Literal(4)).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).In(a, a)).ToList(s);
                }
                public static List<int> Ordered(OrmSession s) =>
                    Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.Lt, Sql.Any(Sql.Select(Sql.Literal(7))))).ToList(s);
                public static List<int> NullSafe(OrmSession s) =>
                    Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).Compare(ComparisonKind.IsDistinctFrom, Sql.All(Sql.Select(Sql.Literal(7))))).ToList(s);
                List<int> Unknown(OrmSession s, DynamicRecord r) =>
                    Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.One()).IsDistinctFrom(r)).ToList(s);
                List<int> Wrong(OrmSession s) {
                    var r = Sql.SelectDynamic(Sql.Literal("text")).First(s);
                    return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.One()).In(r)).ToList(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("SubqueryRecordInputs.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default)
            .Where(s => s.Site.Root.Syntax.ToString().StartsWith("Sql.Select(Sql.Literal(41))", StringComparison.Ordinal)).ToArray();
        int[] expected = [1, 2, 1, 2, 1, 2, 1, 1, 1, 2, 1, 2, 2, 1, 0, 2, 0, 0];
        if (sites.Length != expected.Length + 2 || sites.Skip(expected.Length).Any(s => s.Diagnostic?.Code != "ORMPC004" || s.Plan is not null))
            throw new InvalidDataException("An opaque or mismatched scalar subquery record was accepted.");
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < expected.Length; i++)
        {
            var plan = sites[i].Plan ?? throw new InvalidDataException($"Missing materialized scalar query {i}: {sites[i].Diagnostic}");
            if (plan.Captures.Length != expected[i] || plan.Variants.Single().Templates.Values.Any(t => t.Parameters.Length != expected[i]))
                throw new InvalidDataException($"Wrong scalar record parameter order or count at {i}.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
