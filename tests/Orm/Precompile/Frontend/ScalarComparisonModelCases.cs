using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyScalarComparisons(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        ComparisonBoundaries(basis, profiles);
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Sql.Field(Sql.Two().Between(Sql.One()).And(RawUpperInt)))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal((short)2).NotBetweenSymmetric(Sql.Literal((short)3)).And(RawUpper)))),
        ], ["comparison.staged-upper"], "StagedRangeUpper", ", int RawUpperInt, short RawUpper");
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any<int>(SqlTypes.Int32, 0, 1))))),
             Case(() => Sql.Select(Sql.Field(Sql.One().Gt(Sql.All(values: QuantifiedValues, element: SqlTypes.Int32))))),
             Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any<int>(SqlTypes.Int32, new int[0])))))],
            ["comparison.captured-array"], "CapturedArrayQuantifiers", ", int[] QuantifiedValues");
        VerifyCases(basis, profiles,
        [
            ListCase(() => Sql.Select(Sql.Field(Sql.One().In((IEnumerable<int>)[RawUpperInt, 1])))),
            ListCase(() => Sql.Select(Sql.Field(Sql.One().NotIn(new int[] { RawUpperInt, 1 })))),
            ListCase(() => Sql.Select(Sql.Field(Sql.One().In(new int[0])))),
            ListCase(() => Sql.Select(Sql.Field(Korda.Orm.Compilation.CompiledSqlValues.In(Sql.One(),
                [ParameterCapture.Capture(SqlTypes.Int32, RawUpperInt), ParameterCapture.Capture(SqlTypes.Int32, 1)])))),
            ListCase(() => Sql.Select(Sql.Field(Korda.Orm.Compilation.CompiledSqlValues.NotIn(Sql.One(),
                System.Collections.Immutable.ImmutableArray<CapturedParameter<int>>.Empty)))),
        ], ["comparison.fixed-values", "comparison.fixed-tokens"], "FixedMembership", ", int RawUpperInt");
        VerifyCases(basis, profiles, CapturedComparisonModels(), ["comparison.captured"], "CapturedComparisons", ", short RawLow, short RawUpper");
        VerifyCases(basis, profiles, ComparisonModels(), ["comparison.closed"], "ScalarComparisons");
    }

    private static ArrayCase ListCase<T>(Func<Query<T>> query,
        [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(query))] string source = "") =>
        new(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), profile =>
        {
            var template = SqlRenderer.RenderAndBind(query(), profile).Template;
            return new(template.Id, template.Sql, template.Result, template.Parameters) { Lists = template.ListParameters };
        });

    private const int RawUpperInt = 3;

    private static void ComparisonBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class ComparisonBoundaries
            {
                object Unknown(OrmSession session, Func<SqlComparator> comparator) =>
                    Sql.Select(Sql.Field(Sql.One().CompareWith(comparator(), Sql.One()))).First(session);
                object Invalid(OrmSession session) =>
                    Sql.Select(Sql.Literal(((SqlComparator)999).ToSql())).First(session);
                object WrongModel(OrmSession session) =>
                    Sql.Select(Sql.Literal(Sql.One().IsNull().GetSymmetric())).First(session);
                object Index(OrmSession session) =>
                    Sql.Select(Sql.Two().In(Sql.One()).GetInList()[1].AsField(SqlTypes.Int32)).First(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ComparisonBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Any(s => s.Plan is not null) ||
                !sites.Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008", "ORMPC008"]))
                throw new InvalidDataException("Unexpected closed comparison diagnostics: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
            try { ((SqlComparator)999).ToSql(); throw new InvalidDataException("An invalid operator was accepted."); }
            catch (ArgumentOutOfRangeException e) when (e.Message == sites[1].Diagnostic!.Message) { }
            try { Sql.One().IsNull().GetSymmetric(); throw new InvalidDataException("A null predicate allowed range inspection."); }
            catch (KordaOrmException e) when (e.Message == sites[2].Diagnostic!.Message) { }
            try { _ = Sql.Two().In(Sql.One()).GetInList()[1]; throw new InvalidDataException("An out-of-range position was accepted."); }
            catch (IndexOutOfRangeException e) when (e.Message == sites[3].Diagnostic!.Message) { }
        }
    }

    private static int[] QuantifiedValues => [0, 1];
    private static short RawLow => 1;
    private static short RawUpper => 5;

    private static IEnumerable<ArrayCase> CapturedComparisonModels() =>
    [
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(RawLow).And(Sql.Literal((short)7))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).BetweenSymmetric(RawLow).And(Sql.Literal((short)7))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).BetweenSymmetric(RawLow, RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetween(RawLow).And(Sql.Literal((short)7))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetweenSymmetric(RawLow).And(Sql.Literal((short)7))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetweenSymmetric(RawLow, RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(RawLow, RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(RawLow, Sql.Literal((short)5))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(Sql.Literal((short)5), RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Compare(ComparisonKind.Le, RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).CompareWith(SqlComparator.LessOrEqual, RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetween(RawLow, RawUpper)))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetween(RawLow, Sql.Literal((short)5))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetween(Sql.Literal((short)5), RawUpper)))),
    ];

    private static IEnumerable<ArrayCase> ComparisonModels() =>
    [
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(Sql.Literal((short)1)).And(Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(Sql.Literal((short)4)).And(Sql.Literal((short)8))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).BetweenSymmetric(Sql.Literal((short)4)).And(Sql.Literal((short)8))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).BetweenSymmetric(Sql.Literal((short)4), Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Eq(Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Ge(Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Gt(Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Le(Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Lt(Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Ne(Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetween(Sql.Literal((short)4)).And(Sql.Literal((short)8))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetweenSymmetric(Sql.Literal((short)4)).And(Sql.Literal((short)8))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetweenSymmetric(Sql.Literal((short)4), Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Between(Sql.Literal((short)4), Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Compare(ComparisonKind.Ge, Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Compare(ComparisonKind.Ge, Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Compare(ComparisonKind.Ge, Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).CompareWith(SqlComparator.Greater, Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).CompareWith(SqlComparator.Greater, Sql.Any(Sql.Select(Sql.Literal((short)4))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).CompareWith(SqlComparator.Greater, Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Eq(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Ge(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Gt(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).In(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).IsDistinctFrom(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).IsNotDistinctFrom(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).IsNotNull()))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).IsNull()))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Le(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Lt(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Ne(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotBetween(Sql.Literal((short)4), Sql.Literal((short)4))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).NotIn(Sql.Select(Sql.Literal((short)4)))))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.Inverse().ToSql()))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Like.Mirror() is null))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.Mirror() is not null))),
        Case(() => Sql.Select(Sql.Literal(((SqlComparator)999).SupportsNulls()))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.SupportsNulls()))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.SupportsQuantifier()))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.SupportsSubselect()))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.ToKeyword().Text))),
        Case(() => Sql.Select(Sql.Literal(SqlComparator.Greater.ToSql()))),
        Case(() => Sql.Select(Sql.Literal((short)3).IsNotNull().GetNullTestField().AsField(SqlTypes.Int16))),
        Case(() => Sql.Select(Sql.Literal((int)Sql.Any(Sql.Select(Sql.Literal((short)4))).GetQuantifier()))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Eq(Sql.Any(Sql.Select(Sql.Literal((short)4))).GetQuery())))),
        Case(() => Sql.Select(Sql.Literal(Sql.Literal((short)3).BetweenSymmetric(Sql.Literal((short)4), Sql.Literal((short)3)).GetSymmetric()))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).IsNotNull().WithNullTestField(Sql.Literal((short?)null))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Gt(Sql.Any(Sql.Select(Sql.Literal((short)4))).WithQuantifier(Quantifier.All))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).Le(Sql.Any(Sql.Select(Sql.Literal((short)4))).WithQuery(Sql.Select(Sql.Literal((short)3))))))),
        Case(() => Sql.Select(Sql.Field(Sql.Literal((short)3).BetweenSymmetric(Sql.Literal((short)4), Sql.Literal((short)3)).WithSymmetric(false)))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Ge(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Gt(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Le(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Lt(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Ne(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().CompareWith(SqlComparator.Greater, Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Cardinality(Sql.ArrayType(SqlTypes.Int32), Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()).GetArray().AsField(Sql.ArrayType(SqlTypes.Int32).Type)))),
        Case(() => Sql.Select(Sql.Literal((int)Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()).GetQuantifier()))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()).WithArray(Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One(), Sql.Two())))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()).WithQuantifier(Quantifier.All))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.All(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.All(Sql.ArrayType(SqlTypes.Int32), Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One(), Sql.Two())))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any(SqlTypes.Int32, Sql.One(), Sql.Two()))))),
        Case(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Any(Sql.ArrayType(SqlTypes.Int32), Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One(), Sql.Two())))))),
        Case(() => Sql.Select(Sql.Field(Sql.Two().In(Sql.One(), Sql.Two())))),
        Case(() => Sql.Select(Sql.Field(Sql.Two().NotIn(Sql.One(), Sql.Two())))),
        Case(() => Sql.Select(Sql.Literal(Sql.Exists(Sql.Select(Sql.Two())).GetExistsQuery().Columns.Length))),
        Case(() => Sql.Select(Sql.Two().In(Sql.One(), Sql.Two()).GetInField().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Literal(Sql.Two().In(Sql.One(), Sql.Two()).GetInList().Count))),
        Case(() => Sql.Select(Sql.Literal(Sql.Select(Sql.Two()).IsNull().GetNullTestQuery().Columns.Length))),
        Case(() => Sql.Select(Sql.Literal(Sql.Unique(Sql.Select(Sql.Two())).GetUniqueQuery().Columns.Length))),
        Case(() => Sql.Select(Sql.Field(Sql.Exists(Sql.Select(Sql.Two())).WithExistsQuery(Sql.Select(Sql.One()))))),
        Case(() => Sql.Select(Sql.Field(Sql.Unique(Sql.Select(Sql.Two())).WithUniqueQuery(Sql.Select(Sql.One()))))),
        Case(() => Sql.Select(Sql.Field(Sql.Select(Sql.Two()).IsNotNull()))),
        Case(() => Sql.Select(Sql.Field(Sql.Select(Sql.Two()).IsNull()))),
        Case(() => Sql.Select(Sql.Two().In(Sql.One(), Sql.Two()).GetInList().First!.AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Two().In(Sql.One(), Sql.Two()).GetInList()[1].AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Two().In(Sql.One(), Sql.Two()).GetInList().Last!.AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Literal(Sql.Select(Sql.Two()).IsNotNull().GetNullTestQuery().Columns.Length))),
    ];
}
