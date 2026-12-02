using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    private static SqlOperatorModel<ValueTuple<Field<string>>, Field<string>> Unary =>
        Sql.Lower(Sql.Literal("A")).GetScalarOperator(SqlTypes.Text);
    private static SqlOperatorModel<(Field<double>, Field<double>), Field<double?>> Pair =>
        Sql.Power(Sql.Literal(2D), Sql.Literal(3D)).GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64);
    private static SqlOperatorModel<(Field<string>, Field<string>, Field<int>), Field<string>> Triple =>
        Sql.SplitPart(Sql.Literal("a,b"), Sql.Literal(","), Sql.One()).GetScalarOperator(SqlTypes.Text, SqlTypes.Text, SqlTypes.Int32);
    private static SqlOperatorModel<(Field<double>, Field<double>, Field<double>, Field<int>), Field<int?>> Quartet =>
        Sql.WidthBucket(Sql.Literal(2D), Sql.Literal(0D), Sql.Literal(8D), Sql.Two()).GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64, SqlTypes.Float64, SqlTypes.Int32);
    private static SqlOperatorModel<(TableLike, Field<long>, SampleMethod?, SampleSizeType?, Field<int>?), SampleTable> Sample =>
        Table.Define(Sql.Name("operators")).TableSample(Sql.Literal(50L)).Repeatable(Sql.One()).GetSampleOperator(SqlTypes.Int64, SqlTypes.Int32);
    private static SqlOperatorModel<(SqlType<JsonText?>, Field<JsonText>, Field<string>, JsonPathOutcome, JsonPathOutcome, SqlType<JsonText?>?), Field<JsonText?>> JsonQueryModel =>
        Sql.JsonQuery(Sql.JsonObject(Sql.Literal(2).As("x")), Sql.Literal("$.x")).GetJsonQueryOperator(Sql.GetDataType<JsonText?>(), Sql.GetDataType<JsonText>(), SqlTypes.Text);
    private static SqlOperatorModel<(SqlType<JsonText?>, Field<JsonText>, Field<string>, JsonPathOutcome, JsonPathOutcome, Field<int>?, Field<int>?, SqlType<int>?), Field<int>> JsonValueModel =>
        Sql.JsonValue(Sql.JsonObject(Sql.Literal(2).As("x")), Sql.Literal("$.x")).Returning(SqlTypes.Int32).DefaultOnEmpty(Sql.One()).GetJsonValueOperator(Sql.GetDataType<JsonText?>(), Sql.GetDataType<JsonText>(), SqlTypes.Text);

    private static ArrayCase OperatorCase<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "")
    {
        var item = Case(query, source);
        var expanded = item.Source;
        expanded = expanded.Replace(nameof(Unary) + ".", "Sql.Lower(Sql.Literal(\"A\")).GetScalarOperator(SqlTypes.Text)" + ".", StringComparison.Ordinal);
        expanded = expanded.Replace(nameof(Pair) + ".", "Sql.Power(Sql.Literal(2D), Sql.Literal(3D)).GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64)" + ".", StringComparison.Ordinal);
        expanded = expanded.Replace(nameof(Triple) + ".", "Sql.SplitPart(Sql.Literal(\"a,b\"), Sql.Literal(\",\"), Sql.One()).GetScalarOperator(SqlTypes.Text, SqlTypes.Text, SqlTypes.Int32)" + ".", StringComparison.Ordinal);
        expanded = expanded.Replace(nameof(Quartet) + ".", "Sql.WidthBucket(Sql.Literal(2D), Sql.Literal(0D), Sql.Literal(8D), Sql.Two()).GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64, SqlTypes.Float64, SqlTypes.Int32)" + ".", StringComparison.Ordinal);
        expanded = expanded.Replace(nameof(Sample) + ".", "Table.Define(Sql.Name(\"operators\")).TableSample(Sql.Literal(50L)).Repeatable(Sql.One()).GetSampleOperator(SqlTypes.Int64, SqlTypes.Int32)" + ".", StringComparison.Ordinal);
        expanded = expanded.Replace(nameof(JsonQueryModel) + ".", "Sql.JsonQuery(Sql.JsonObject(Sql.Literal(2).As(\"x\")), Sql.Literal(\"$.x\")).GetJsonQueryOperator(Sql.GetDataType<JsonText?>(), Sql.GetDataType<JsonText>(), SqlTypes.Text)" + ".", StringComparison.Ordinal);
        expanded = expanded.Replace(nameof(JsonValueModel) + ".", "Sql.JsonValue(Sql.JsonObject(Sql.Literal(2).As(\"x\")), Sql.Literal(\"$.x\")).Returning(SqlTypes.Int32).DefaultOnEmpty(Sql.One()).GetJsonValueOperator(Sql.GetDataType<JsonText?>(), Sql.GetDataType<JsonText>(), SqlTypes.Text)" + ".", StringComparison.Ordinal);
        return item with { Source = expanded };
    }

    internal static void VerifyOperators(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyOperatorBoundaries(basis, profiles);
        VerifyCases(basis, profiles,
        [
            OperatorCase(() => Sql.Select(Sql.Pi())),
            OperatorCase(() => Sql.Select(Sql.Tau())),
            OperatorCase(() => Sql.Select(Sql.Rand())),
            OperatorCase(() => Sql.Select(Sql.Literal(Sql.Pi().GetScalarOperator().GetArguments().Length))),
            OperatorCase(() => Sql.Select(Sql.Pi().GetScalarOperator().GetConstructor()(default))),
            OperatorCase(() => Sql.Select(Pair.GetConstructor()((Sql.Literal(3D), Sql.Literal(2D))))),
            OperatorCase(() => Sql.Select(Sql.Field(Sql.One().Eq(Sql.Two()).Swap()))),
            OperatorCase(() => Sql.Select(Sql.BitAnd(Sql.One(), Sql.Two()).Swap())),
            OperatorCase(() => Sql.Select(Sql.BitAnd(Sql.One(), Sql.Two()).Converse())),
            OperatorCase(() => Sql.Select(Unary.WithArg1(Unary.GetArg1()))),
            OperatorCase(() => Sql.Select(Pair.WithArg1(Pair.GetArg1()))),
            OperatorCase(() => Sql.Select(Pair.WithArg2(Pair.GetArg2()))),
            OperatorCase(() => Sql.Select(Triple.WithArg1(Triple.GetArg1()))),
            OperatorCase(() => Sql.Select(Triple.WithArg2(Triple.GetArg2()))),
            OperatorCase(() => Sql.Select(Triple.WithArg3(Triple.GetArg3()))),
            OperatorCase(() => Sql.Select(Quartet.WithArg1(Quartet.GetArg1()))),
            OperatorCase(() => Sql.Select(Quartet.WithArg2(Quartet.GetArg2()))),
            OperatorCase(() => Sql.Select(Quartet.WithArg3(Quartet.GetArg3()))),
            OperatorCase(() => Sql.Select(Quartet.WithArg4(Quartet.GetArg4()))),
            OperatorCase(() => Sql.Select(Sql.One()).From(Sample.WithArg1(Sample.GetArg1()).GetTable())),
            OperatorCase(() => Sql.Select(Sql.One()).From(Sample.WithArg2(Sample.GetArg2()).GetTable())),
            OperatorCase(() => Sql.Select(Sql.One()).From(Sample.WithArg3(Sample.GetArg3()).GetTable())),
            OperatorCase(() => Sql.Select(Sql.One()).From(Sample.WithArg4(Sample.GetArg4()).GetTable())),
            OperatorCase(() => Sql.Select(Sql.One()).From(Sample.WithArg5(Sample.GetArg5()).GetTable())),
            OperatorCase(() => Sql.Select(JsonQueryModel.WithArg1(JsonQueryModel.GetArg1()).GetJsonQueryPath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonQueryModel.WithArg2(JsonQueryModel.GetArg2()).GetJsonQueryPath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonQueryModel.WithArg3(JsonQueryModel.GetArg3()).GetJsonQueryPath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonQueryModel.WithArg4(JsonQueryModel.GetArg4()).GetJsonQueryPath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonQueryModel.WithArg5(JsonQueryModel.GetArg5()).GetJsonQueryPath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonQueryModel.WithArg6(JsonQueryModel.GetArg6()).GetJsonQueryPath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg1(JsonValueModel.GetArg1()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg2(JsonValueModel.GetArg2()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg3(JsonValueModel.GetArg3()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg4(JsonValueModel.GetArg4()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg5(JsonValueModel.GetArg5()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg6(JsonValueModel.GetArg6()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg7(JsonValueModel.GetArg7()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(JsonValueModel.WithArg8(JsonValueModel.GetArg8()).GetJsonValuePath().AsField(SqlTypes.Text))),
            OperatorCase(() => Sql.Select(Triple.WithArg3(Sql.Two()))),
            OperatorCase(() => Sql.Select(Sql.Literal((int)JsonValueModel.WithArg4(JsonPathOutcome.Error).GetJsonOnEmpty()))),
        ], ["operator.closed", "scalar.zero-operand"], "OperatorPositions");
    }

    private static void VerifyOperatorBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class OperatorBoundaries {
                object WrongDegree(OrmSession s) => Sql.Select(Sql.Lower(Sql.Literal("x")).GetScalarOperator(SqlTypes.Text, SqlTypes.Text).GetArg1()).First(s);
                object WrongType(OrmSession s) => Sql.Select(Sql.Lower(Sql.Literal("x")).GetScalarOperator(SqlTypes.Int32).GetArg1()).First(s);
                object Unknown(OrmSession s, Func<Field<string>> field) => Sql.Select(field().GetScalarOperator(SqlTypes.Text).GetArg1()).First(s);
                object Asymmetric(OrmSession s) => Sql.Select(Sql.Field(Sql.One().Gt(Sql.Two()).Swap())).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("OperatorBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Any(s => s.Plan != null) || !sites.Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC008", "ORMPC008", "ORMPC004", "ORMPC008"]))
                throw new InvalidDataException("A SQL operator with a wrong degree, witness, opaque source or asymmetric comparison was accepted: " +
                    string.Join(", ", sites.Select(s => s.Diagnostic)));
            Match(() => Sql.Lower(Sql.Literal("x")).GetScalarOperator(SqlTypes.Text, SqlTypes.Text), 0);
            Match(() => Sql.Lower(Sql.Literal("x")).GetScalarOperator(SqlTypes.Int32), 1);
            Match(() => Sql.One().Gt(Sql.Two()).Swap(), 3);
            void Match(Action ordinary, int index)
            {
                try { ordinary(); throw new InvalidDataException("Invalid ordinary SQL operator model was accepted."); }
                catch (KordaOrmException e) when (e.Message == sites[index].Diagnostic!.Message) { }
            }
        }
    }
}
