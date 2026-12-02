using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class ArrayQueryCases
{
    private static SqlModelList<SqlFieldOperand> ModelParts => new([SqlFieldOperand.From(Sql.One()), SqlFieldOperand.From(Sql.Two())]);
    private static SqlModelPair<string, SqlFieldOperand> ModelPair => new("first", SqlFieldOperand.From(Sql.One()));
    private static SqlModelMap<string, SqlFieldOperand> ModelMap =>
        new(new Dictionary<string, SqlFieldOperand> { ["first"] = SqlFieldOperand.From(Sql.One()), ["second"] = SqlFieldOperand.From(Sql.Two()) });

    private static ArrayCase CollectionCase<T>(Func<Query<T>> query, [CallerArgumentExpression(nameof(query))] string source = "")
    {
        var example = Case(query, source);
        return example with { Source = example.Source
            .Replace(nameof(ModelParts), "new SqlModelList<SqlFieldOperand>([SqlFieldOperand.From(Sql.One()), SqlFieldOperand.From(Sql.Two())])", StringComparison.Ordinal)
            .Replace(nameof(ModelPair) + ".", "new SqlModelPair<string, SqlFieldOperand>(\"first\", SqlFieldOperand.From(Sql.One())).", StringComparison.Ordinal)
            .Replace(nameof(ModelMap) + ".", "new SqlModelMap<string, SqlFieldOperand>(new Dictionary<string, SqlFieldOperand> { [\"first\"] = SqlFieldOperand.From(Sql.One()), [\"second\"] = SqlFieldOperand.From(Sql.Two()) }).", StringComparison.Ordinal) };
    }

    internal static void VerifyModelCollections(CSharpCompilation compilation, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(compilation, profiles,
        [
            CollectionCase(() => Sql.Select(Sql.Literal(ModelParts.Collect(parts => parts.Count)))),
            CollectionCase(() => Sql.Select(ModelParts.Collect(parts => parts[1]).AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelParts.Concat([SqlFieldOperand.From(Sql.Zero())]).Last!.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(Sql.Literal(ModelParts.GetEnumerator().MoveNext()))),
            CollectionCase(() => Sql.Select(ModelParts.Remove(0).First!.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelParts.Remove(9).Last!.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelParts.RemoveFirst().First!.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelParts.RemoveLast().Last!.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelParts.Set(1, SqlFieldOperand.From(Sql.Zero()))[1].AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelParts.SetAll(0, [SqlFieldOperand.From(Sql.Two()), SqlFieldOperand.From(Sql.Zero())])[1].AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(Sql.Literal(ModelPair.WithFirst("second").First))),
            CollectionCase(() => Sql.Select(ModelPair.WithSecond(SqlFieldOperand.From(Sql.Two())).Second.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(ModelMap.Tuples[1].Second.AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(Sql.Literal(SqlFieldOperand.From(Sql.One()).Type.Id.Value))),
            CollectionCase(() => Sql.Select(Sql.Literal(SqlFieldOperand.From(Sql.One()).ConversionId is null))),
            CollectionCase(() => Sql.Select(Sql.E())),
            CollectionCase(() => Sql.Select(Sql.UnaryPlus(Sql.Literal("same")))),
            CollectionCase(() => Sql.Select(Sql.Literal(7).Modulo(Sql.Two()).GetModDividend().AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(Sql.Literal(7).Modulo(Sql.Two()).GetModDivisor().AsField(SqlTypes.Int32))),
            CollectionCase(() => Sql.Select(Sql.Literal(7).Modulo(Sql.Two()).WithModDividend(Sql.Literal(9)))),
            CollectionCase(() => Sql.Select(Sql.Literal(7).Modulo(Sql.Two()).WithModDivisor(Sql.Literal(3)))),
        ], ["model.collection", "numeric.constant", "numeric.closed-model"], "ModelCollections");
        VerifyCollectionBoundaries(compilation, profiles);
    }

    private static void VerifyCollectionBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System; using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution;
            class Models {
                object Unknown(OrmSession s, Func<IReadOnlyList<SqlFieldOperand>,int> selector) => Sql.Select(Sql.Literal(
                    new SqlModelList<SqlFieldOperand>([SqlFieldOperand.From(Sql.One())]).Collect(selector))).First(s);
                object BadIndex(OrmSession s) => Sql.Select(
                    new SqlModelList<SqlFieldOperand>([SqlFieldOperand.From(Sql.One())]).Collect(xs => xs[4]).AsField(SqlTypes.Int32)).First(s);
                object? Decrement(OrmSession s) { var t = Table.Define(Sql.Name("sample"));
                    return Sql.Select(Sql.CubridDecrNullable(t.Column("n", SqlTypes.NullableInt32))).From(t).First(s); }
                object? Increment(OrmSession s) { var t = Table.Define(Sql.Name("sample"));
                    return Sql.Select(Sql.CubridIncrNullable(t.Column("n", SqlTypes.NullableInt32))).From(t).First(s); }
                object? NonColumn(OrmSession s) => Sql.Select(Sql.CubridIncrNullable(Sql.Literal((int?)7))).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("CollectionBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        var cases = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
            Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
            [.. profiles.Select(profile => profile with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (cases.Length != 5 || cases.Any(c => c.Plan != null) ||
            !cases.Select(c => c.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC027", "ORMPC027", "ORMPC008"]))
            throw new InvalidDataException("Incorrect collection or CUBRID boundaries: " + string.Join(", ", cases.Select(c => c.Diagnostic)));
        foreach (var profile in profiles)
        {
            var table = Table.Define(Sql.Name("sample"));
            var field = table.Column("n", SqlTypes.NullableInt32);
            foreach (var (query, site) in new[] { (Sql.Select(Sql.CubridDecrNullable(field)).From(table), cases[2]),
                    (Sql.Select(Sql.CubridIncrNullable(field)).From(table), cases[3]) })
            {
                try { SqlRenderer.Render(query, profile.Profile); throw new InvalidDataException("The four-provider matrix accepted CUBRID mutation."); }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" &&
                    site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name && p.Reason == e.Operation)) { }
            }
        }
    }
}
