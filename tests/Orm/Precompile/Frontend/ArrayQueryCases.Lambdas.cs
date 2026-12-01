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
    private static IEnumerable<ArrayCase> LambdaCases() =>
    [
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Integers, Numbers, Integers, x => x)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Integers, Numbers, Integers, Sql.Lambda("same", SqlTypes.Int32, x => x)).WithArrayMapMapper(Sql.ArrayMap(Integers, Numbers, Integers, x => x)
            .GetArrayMapMapper(SqlTypes.Int32, SqlTypes.Int32))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Integers, Numbers, Integers, Sql.Lambda("same", SqlTypes.Int32, x => x)).WithArrayMapArray(Sql.Array(Integers, Sql.Two()))
            .GetArrayMapArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFilter(Integers, Numbers, x => x.Gt(Sql.One()))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFilter(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayFilterPredicate(Sql.ArrayFilter(Integers, Numbers, x => x.Gt(Sql.One()))
            .GetArrayFilterPredicate(SqlTypes.Int32))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFilter(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayFilterArray(Sql.Array(Integers, Sql.One()))
            .GetArrayFilterArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers, x => x.Eq(Sql.One())))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayAnyMatchPredicate(Sql.ArrayAnyMatch(Integers, Numbers, x => x.Eq(Sql.One()))
            .GetArrayAnyMatchPredicate(SqlTypes.Int32)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayAnyMatch(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayAnyMatchArray(Sql.Array(Integers, Sql.One()))
            .GetArrayAnyMatchArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAllMatch(Integers, Numbers, x => x.Eq(Sql.One())))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAllMatch(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayAllMatchPredicate(Sql.ArrayAllMatch(Integers, Numbers, x => x.Eq(Sql.One()))
            .GetArrayAllMatchPredicate(SqlTypes.Int32)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayAllMatch(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayAllMatchArray(Sql.Array(Integers, Sql.One()))
            .GetArrayAllMatchArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayNoneMatch(Integers, Numbers, x => x.Eq(Sql.One())))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayNoneMatch(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayNoneMatchPredicate(Sql.ArrayNoneMatch(Integers, Numbers, x => x.Eq(Sql.One()))
            .GetArrayNoneMatchPredicate(SqlTypes.Int32)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayNoneMatch(Integers, Numbers, Sql.Lambda("same", SqlTypes.Int32, x => x.Gt(Sql.Zero()))).WithArrayNoneMatchArray(Sql.Array(Integers, Sql.One()))
            .GetArrayNoneMatchArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Integers, Numbers, Integers,
            Sql.Lambda(Sql.Lambda("same", SqlTypes.Int32, x => x).Argument, Sql.Two()))))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers,
            Sql.Lambda(Sql.Lambda("same", SqlTypes.Int32, x => Sql.True()).Argument, Sql.True())))),
        Case(() => Sql.Select(Sql.Lambda(Sql.Variable("same", SqlTypes.Int32), Sql.Two()).Result)),
        Case(() => Sql.Select(Sql.One()).Where(Sql.Lambda(Sql.Variable("same", SqlTypes.Int32), Sql.False()).Result)),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFilter(Integers, Numbers, x => Sql.ArrayAnyMatch(Integers, Numbers, y => y.Eq(x)))))),
        Case(() => Sql.Select(Sql.Cardinality(Strings, Sql.ArrayMap(Integers, Numbers, Strings,
            Sql.Lambda("same", SqlTypes.Int32, _ => Sql.Literal<string?>(null)))))),
        Case(() => Sql.Select(Sql.Cardinality(Strings, Sql.ArrayFilter(Strings, Words,
            Sql.Lambda("same", SqlTypes.NullableText, text => text.Eq(Sql.Literal<string?>("a"))))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Strings, Words, Integers, Sql.Lambda("word", SqlTypes.NullableText, _ => Sql.Two())))))
    ];

    private static void LambdaBoundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string methods = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class LambdaBoundaries
            {
                int Foreign(OrmSession s) => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers,
                    Sql.Lambda("same", SqlTypes.Int32, x => Sql.Variable("same", SqlTypes.Int32).Eq(x)))).First(s);
                int Duplicate(OrmSession s) => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers, x =>
                    Sql.ArrayAnyMatch(Integers, Numbers, Sql.Lambda(x, x.Eq(Sql.One()))))).First(s);
                int Opaque(OrmSession s, Func<Field<int>, Condition> callback) =>
                    Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers, callback)).First(s);
                int Callback(OrmSession s, Func<Field<int>, Condition> callback) =>
                    Sql.Select(Sql.One()).Where(Sql.ArrayAllMatch(Integers, Numbers, x => callback(x))).First(s);
            }
            """;
        var source = SourceText.From(Expand(methods), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("LambdaBoundaries.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        string foreign = Failure(Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers,
            Sql.Lambda("same", SqlTypes.Int32, x => Sql.Variable("same", SqlTypes.Int32).Eq(x)))), "KORM-SCOPE-001");
        string duplicate = Failure(Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, Numbers, x =>
            Sql.ArrayAnyMatch(Integers, Numbers, Sql.Lambda(x, x.Eq(Sql.One()))))), "KORM-SCOPE-002");

        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites is not [{ Plan: null, Diagnostic.Code: "ORMPC008" }, { Plan: null, Diagnostic.Code: "ORMPC008" },
                { Plan: null, Diagnostic.Code: "ORMPC004" }, { Plan: null, Diagnostic.Code: "ORMPC004" }] ||
                sites[0].Diagnostic!.Message != foreign || sites[1].Diagnostic!.Message != duplicate)
                throw new InvalidDataException("Unexpected lexical SQL lambda diagnostics: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
        }

        static string Failure(Query<int> query, string code)
        {
            try { SqlRenderer.Render(query, PostgreSqlProfile.Create()); }
            catch (KordaOrmException error) when (error.Code == code) { return error.Message; }
            throw new InvalidDataException("Expected " + code);
        }
    }
}
