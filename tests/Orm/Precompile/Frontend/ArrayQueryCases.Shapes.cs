using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class ArrayQueryCases
{
    private static IEnumerable<ArrayCase> ShapeCases() =>
    [
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.Array(Integers, (IEnumerable<int>)new int[0])))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.Array(Integers, (IEnumerable<int>)[RuntimeElement, 7, RuntimeElement])))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.Array(Integers, new[] { RuntimeElement, 13 }), Sql.Two(), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFill(Integers, RuntimeElement, new[] { RuntimeElement })))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.ArrayFill(Integers, Sql.One(), [RuntimeElement], [0]), Sql.Zero(), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFill(Integers, Sql.Two(), new int[1], bounds: null)))),
        Case(() => Sql.Select(Sql.Cardinality(Strings, Sql.StringToArray(Strings, Sql.Literal("a,X"), RuntimeText)))),
        Case(() => Sql.Select(Sql.ArrayGet(Strings, Sql.StringToArray(Strings, Sql.Literal("a,X"), ",", null), Sql.Two(), SqlTypes.NullableText))),
        Case(() => Sql.Select(Sql.ArrayGet(Strings, Sql.StringToArray(Strings, Sql.Literal("a,X"), ",", "X"), Sql.Two(), SqlTypes.NullableText)))
    ];

    private static void ShapeBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string methods = """
            #nullable enable
            using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution;
            class Shapes
            {
                int? Deferred(OrmSession s, IEnumerable<int> values) => Sql.Select(Sql.Cardinality(Integers, Sql.Array(Integers, values))).First(s);
                int? Spread(OrmSession s, int[] values) => Sql.Select(Sql.Cardinality(Integers, Sql.Array(Integers, (IEnumerable<int>)[1, ..values]))).First(s);
                int? Dimensions(OrmSession s, int[] size) => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFill(Integers, 1, size))).First(s);
                int? Bounds(OrmSession s, int[]? bounds) => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFill(Integers, Sql.One(), [1], bounds))).First(s);
                int? Invalid(OrmSession s) => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFill(Integers, 1, new[] { 1, 2 }))).First(s);
                int? Marker(OrmSession s, string? marker) => Sql.Select(Sql.Cardinality(Strings, Sql.StringToArray(Strings, Sql.Literal("a,b"), ",", marker))).First(s);
            }
            """;
        var source = SourceText.From(Expand(methods), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("ArrayShapes.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            string[] expected = ["ORMPC004", "ORMPC004", "ORMPC004", "ORMPC004", "ORMPC008", "ORMPC004"];
            if (sites.Any(s => s.Plan is not null) || !sites.Select(s => s.Diagnostic?.Code).SequenceEqual(expected))
                throw new InvalidDataException("Unexpected SQL array shape proofs: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
        }
    }
}
