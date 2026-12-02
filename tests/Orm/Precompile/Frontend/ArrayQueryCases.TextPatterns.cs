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
    internal static void VerifyTextPatterns(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles,
        [
            Case(() => Sql.Select(Sql.Concat())),
            Case(() => Sql.Select(Sql.Concat(new Field<string?>[] { Sql.Literal<string?>("a"), Sql.Literal<string?>(null) }))),
            Case(() => Sql.Select(Sql.Concat(Sql.Literal<string?>("a"), new Field<string?>[] { Sql.Literal<string?>("b") }))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>(","), new Field<string?>[] { Sql.Literal<string?>("a") }))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>("|"), (IReadOnlyCollection<Field<string?>>)new Field<string?>[] { Sql.Literal<string?>("b") }))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>("|"), new Field<string?>[] { Sql.Literal<string?>("b") }).GetConcatWsSeparator().AsField(SqlTypes.NullableText))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>("|"), new Field<string?>[] { Sql.Literal<string?>("b") }).GetConcatWsValues()[0].AsField(SqlTypes.NullableText))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>("|"), new Field<string?>[] { Sql.Literal<string?>("b") }).WithConcatWsValues([Sql.Literal<string?>("c")]))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>("|"), new Field<string?>[] { Sql.Literal<string?>("b") }).WithConcatWsSeparator(Sql.Literal(",")))),
            Case(() => Sql.Select(TextFields.Concat(Sql.Literal("x"), Sql.Literal("y")))),
            Case(() => Sql.Select(TextFields.ConcatNullable(Sql.Literal<string?>(null), Sql.Literal<string?>("y")))),
            Case(() => Sql.Select(TextFields.Lower(Sql.Literal("X")))),
            Case(() => Sql.Select(TextFields.LowerNullable(Sql.Literal<string?>(null)))),
            Case(() => Sql.Select(TextFields.Upper(Sql.Literal("y")))),
            Case(() => Sql.Select(TextFields.UpperNullable(Sql.Literal<string?>(null)))),
            Case(() => Sql.Select(TextFields.Length(Sql.Literal("xy")))),
            Case(() => Sql.Select(TextFields.LengthNullable(Sql.Literal<string?>(null)))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal(new byte[] { 97 }).BinaryLike(Sql.Literal(new byte[] { 37 }))))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal(new byte[] { 97 }).NotBinaryLike(Sql.Literal(new byte[] { 37 }))))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal(new byte[] { 97 }).BinaryLike(Sql.Any(Sql.Select(Sql.Literal(new byte[] { 37 }))))))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal(new byte[] { 97 }).NotBinaryLike(Sql.All(Sql.Select(Sql.Literal(new byte[] { 37 }))))))),
            Case(() => Sql.Select(Sql.Literal(Sql.Literal("a").Like(Sql.Literal("%")).Escape('!').GetPatternEscape() is '!'))),
            Case(() => Sql.Select(Sql.Literal(Sql.Literal("a").Like(Sql.Literal("%")).GetPatternEscape() is null))),
            Case(() => Sql.Select(Sql.Literal((int)Sql.Literal("a").Like(Sql.Any(Sql.Select(Sql.Literal("%")))).GetQuantifiedPattern(SqlTypes.Text).GetQuantifier()))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal("a").Like(Sql.Any(Sql.Select(Sql.Literal("b%")))).WithQuantifiedPattern(Sql.All(Sql.Select(Sql.Literal("%"))))))),
            Case(() => Sql.Select(Sql.Concat(new string?[] { "a", null, RuntimeText }))),
            Case(() => Sql.Select(Sql.Concat(Sql.Literal<string?>("a"), new string?[] { RuntimeText }))),
            Case(() => Sql.Select(Sql.Concat(Sql.Literal("a"), new char[] { 'b', 'c' }))),
            Case(() => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>(","), new string?[] { null, RuntimeText }))),
            Case(() => Sql.Select(Sql.ConcatWs(RuntimeText, new Field<string?>[] { Sql.Literal<string?>("a") }))),
            Case(() => Sql.Select(Sql.ConcatWs(RuntimeText, (IReadOnlyCollection<Field<string?>>) new Field<string?>[] { Sql.Literal<string?>("a") }))),
            Case(() => Sql.Select(Sql.ConcatWs(RuntimeText, new string?[] { "a", null }))),
            Case(() => Sql.Select(TextFields.Concat(Sql.Literal("x"), RuntimeText))),
            Case(() => Sql.Select(TextFields.ConcatNullable(Sql.Literal<string?>(null), RuntimeText))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal(new byte[] { 97 }).BinaryLike(new byte[] { 37 })))),
            Case(() => Sql.Select(Sql.Field(Sql.Literal(new byte[] { 97 }).NotBinaryLike(new byte[] { 37 })))),
        ], ["text.closed-model", "text.captured"], "TextPatterns", ", string RuntimeText");
        const string source = """
            using Korda.Orm; using Korda.Orm.Execution;
            class Boundaries {
                string? UnknownArray(OrmSession s, string?[] values) => Sql.Select(Sql.Concat(values)).First(s);
                string? UnknownSpread(OrmSession s, string?[] values) => Sql.Select(Sql.Concat((string?[])[..values])).First(s);
                int WrongField(OrmSession s) => Sql.Select(Sql.ConcatWs(Sql.Literal<string?>("|"), new Field<string?>[] { })
                    .GetConcatWsSeparator().AsField(SqlTypes.Int32)).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("TextBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(text.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 3 || sites.Any(site => site.Plan is not null) ||
                !sites.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC008"]))
                throw new InvalidDataException("The text compiler accepted an unproved arity or an incompatible field descriptor.");
        }
    }
}
