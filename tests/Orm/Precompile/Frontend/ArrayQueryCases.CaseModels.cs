using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyCaseModels(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()).Else(Sql.Two()).GetSearchedBranches().First!.Second.AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.Two()).Else(Sql.Zero()).GetValueBranches().First!.First.AsField(SqlTypes.Int32))),
            Case(() => Sql.Select(Sql.Case(SqlTypes.Int32).When(Sql.True(), Sql.One()).Else(Sql.Two()).WithSearchedBranches(
                Sql.Case(SqlTypes.Int32).When(Sql.False(), Sql.One()).When(Sql.True(), Sql.Zero()).Else(Sql.Two()).GetSearchedBranches()))),
            Case(() => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.Zero(), Sql.Zero()).Else(Sql.Two()).WithValueBranches(
                Sql.Case(Sql.One(), SqlTypes.Int32).When(Sql.One(), Sql.Two()).When(Sql.One(), Sql.Zero()).Else(Sql.One()).GetValueBranches()))),
            Case(() => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).MapFields(
                new KeyValuePair<Field<int>,Field<string>>[] { new(Sql.One(), Sql.Literal("first")), new(Sql.One(), Sql.Literal("second")) }).Else(Sql.Literal("miss")))),
            Case(() => Sql.Select(Sql.Case(Sql.Two()).MapFields(
                new KeyValuePair<Field<int>,Field<string>>[] { new(Sql.One(), Sql.Literal("first")), new(Sql.Two(), Sql.Literal("second")) }).Else(Sql.Literal("miss")))),
            Case(() => Sql.Select(Sql.Decode(Sql.Two(), Sql.Literal("miss"),
                new (Field<int>,Field<string>)[] { (Sql.One(), Sql.Literal("first")), (Sql.Two(), Sql.Literal("second")) }))),
            Case(() => Sql.Select(Sql.Case(Sql.One(), SqlTypes.Text).MapValues(new KeyValuePair<int,string>[] {
                new(RuntimeElement, "first"), new(1, "second") }).Else(Sql.Literal("miss")))),
            Case(() => Sql.Select(Sql.Case(Sql.One()).MapValues(new KeyValuePair<int,string>[] {
                new(2, RuntimeText), new(1, "second") }, SqlTypes.Text).Else(Sql.Literal("miss")))),
            Case(() => Sql.Select(Sql.Choose(Sql.One(), SqlTypes.Int32, SqlTypes.NullableInt32, new int[] { RuntimeElement, 2 }))),
            Case(() => Sql.Select(Sql.Choose(2, SqlTypes.Int32, SqlTypes.NullableInt32, new int[] { 1, RuntimeElement }))),
            Case(() => Sql.Select(Sql.Decode(RuntimeElement, SqlTypes.Int32, "missing", SqlTypes.Text,
                new (int,string)[] { (1, RuntimeText), (2, "second") }))),
            Case(() => Sql.Select(Sql.Decode(RuntimeElement, 3, 4))),
            Case(() => Sql.Select(Sql.DecodeReference(RuntimeElement, 2, RuntimeText))),
            Case(() => Sql.Select(Sql.One().Decode(1, RuntimeElement))),
            Case(() => Sql.Select(Sql.One().DecodeReference(1, RuntimeText))),
            Case(() => Sql.Select(Sql.Field(Sql.One(), new int[] { 4, RuntimeElement, 1 }))),
            Case(() => Sql.Select(Sql.Decode(RuntimeElement, 1, 30, new object?[] { 2, 40, 50 }))),
            Case(() => Sql.Select(Sql.DecodeReference(RuntimeElement, 1, RuntimeText, new object?[] { 2, "yes" }))),
            Case(() => Sql.Select(Sql.One().Decode(2, 30, new object?[] { 1, RuntimeElement, 50 }))),
            Case(() => Sql.Select(Sql.One().DecodeReference(1, RuntimeText, new object?[] { "miss" }))),
        ], ["conditional.closed-model", "conditional.captured"], "ConditionalModels", ", int RuntimeElement, string RuntimeText");
        var source = SourceText.From("""
            using Korda.Orm; using Korda.Orm.Execution; using System.Collections.Generic;
            class ConditionalBoundaries {
                int? RuntimeTail(OrmSession s, object?[] tail) => Sql.Select(Sql.Decode(1, 2, 3, tail)).First(s);
                int? WrongBox(OrmSession s) => Sql.Select(Sql.Decode(1, 2, 3, new object?[] { "wrong" })).First(s);
                string OpaqueMap(OrmSession s, IEnumerable<KeyValuePair<int,string>> entries) =>
                    Sql.Select(Sql.Case(Sql.One()).MapValues(entries, SqlTypes.Text).Else(Sql.Literal("miss"))).First(s);
                int InvalidModel(OrmSession s) => Sql.Select(Sql.Literal(Sql.One().GetSearchedBranches().Count)).First(s);
            }
            """, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("ConditionalBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Require, SqlPrecompilePolicy.Auto })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 4 || sites.Any(s => s.Plan is not null) ||
                !sites.Select(s => s.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC004", "ORMPC008"]))
                throw new InvalidDataException("An opaque sequence, unknown boxed carrier or incompatible CASE model escaped proof: " +
                    string.Join(", ", sites.Select(s => s.Diagnostic)));
        }
    }
}
