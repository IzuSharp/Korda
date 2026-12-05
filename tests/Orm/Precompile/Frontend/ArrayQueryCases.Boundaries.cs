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
    private static void Boundaries(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System;
            using Korda.Orm;
            using Korda.Orm.Execution;
            class ArrayBoundaries
            {
                int? Opaque(OrmSession s, Func<Field<int>[]> fields) =>
                    Sql.Select(Sql.Cardinality(Integers, Sql.Array(Integers, fields()))).First(s);
                int WrongType(OrmSession s) =>
                    Sql.Select(Sql.ArrayRemove(Integers, Numbers, Sql.One()).WithArrayRemoveRemove(Sql.Literal("wrong"))
                        .GetArrayRemoveRemove().AsField(SqlTypes.Int32)).First(s);
                int? NonRepeatablePosition(OrmSession s, int position) =>
                    Sql.Select(Arrays.Element(Numbers, position)).First(s);
                int WrongModel(OrmSession s) => Sql.Select(Numbers.GetArrayAppendAppend().AsField(SqlTypes.Int32)).First(s);
            }
            """;
        var source = SourceText.From(Expand(code), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("ArrayBoundaries.cs"));
        var catalog = MethodBindingCatalog.Core;
        string typeError = Diagnostic(() => Sql.ArrayRemove(Integers, Numbers, Sql.One()).WithArrayRemoveRemove(Sql.Literal("wrong")), "KORM-TYPE-003");
        string modelError = Diagnostic(() => Numbers.GetArrayAppendAppend(), "KORM-QUERY-004");
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(basis.AddSyntaxTrees(tree), tree, tree.FilePath,
                Convert.ToHexStringLower(source.GetChecksum().AsSpan()), policy, profiles, catalog.Bindings, catalog.Matches, default);
            if (sites is not [{ Plan: null, Diagnostic.Code: "ORMPC004" }, { Plan: null, Diagnostic.Code: "ORMPC008" },
                { Plan: null, Diagnostic.Code: "ORMPC004" }, { Plan: null, Diagnostic.Code: "ORMPC008" }] ||
                sites[1].Diagnostic!.Message != typeError || sites[3].Diagnostic!.Message != modelError)
                throw new InvalidDataException("Array model and unproved source diagnostics: " + string.Join(", ", sites.Select(s => s.Diagnostic)));
        }

        static string Diagnostic(Action invoke, string code)
        {
            try { invoke(); }
            catch (KordaOrmException e) when (e.Code == code) { return e.Message; }
            throw new InvalidDataException("Expected " + code);
        }
    }
}
