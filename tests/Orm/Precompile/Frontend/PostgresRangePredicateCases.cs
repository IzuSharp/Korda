using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class PostgresRangePredicateCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App
            {
                int Near(System.Func<SqlRange<int>> range, System.Func<int> item, OrmSession session) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(
                        value: Sql.Value(item()), range: AdvancedTypeCatalog.Int4Range.Value(range()),
                        declaration: (AdvancedTypeCatalog.Int4Range))).FirstOrDefault(session);
                int Far(SqlRange<long> range, long item, OrmSession session) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(AdvancedTypeCatalog.Int8Range,
                        AdvancedTypeCatalog.Int8Range.Value(range), Sql.Value(item)).Not()).FirstOrDefault(session);
                int Width(SqlRange<int> range, long item, OrmSession session) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(AdvancedTypeCatalog.Int4Range,
                        AdvancedTypeCatalog.Int4Range.Value(range), Sql.Value(item))).FirstOrDefault(session);
                int Opaque(PostgresTypeDeclaration<SqlRange<int>> declaration, SqlRange<int> range, int item, OrmSession session) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(declaration,
                        AdvancedTypeCatalog.Int4Range.Value(range), Sql.Value(item))).FirstOrDefault(session);
                int Nullable4(SqlRange<int> range, int? value, OrmSession session) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(AdvancedTypeCatalog.Int4Range,
                        AdvancedTypeCatalog.Int4Range.Value(range), Sql.Value(value, SqlTypes.NullableInt32))).FirstOrDefault(session);
                int Nullable8(SqlRange<long> range, long? value, OrmSession session) =>
                    Sql.Select(Sql.One()).Where(Sql.RangeContains(AdvancedTypeCatalog.Int8Range,
                        AdvancedTypeCatalog.Int8Range.Value(range), Sql.Value(value, SqlTypes.NullableInt64)).Not()).FirstOrDefault(session);
                int WrongFamily(string text, OrmSession session) => Sql.Select(Sql.One()).Where(Sql.RangeContains(
                    AdvancedTypeCatalog.Citext, AdvancedTypeCatalog.Citext.Value(text), Sql.Value(1))).FirstOrDefault(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RangePredicates.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var candidates = profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var checksum = Convert.ToHexStringLower(text.GetChecksum().AsSpan());
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, checksum, SqlPrecompilePolicy.Require,
            candidates, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 7 || sites[2].Diagnostic?.Code != "ORMPC008" ||
            sites[3].Diagnostic?.Code != "ORMPC012" || sites[6].Diagnostic?.Code != "ORMPC008")
            throw new InvalidOperationException("A range mismatch or an application declaration lost its exact diagnostic: " +
                string.Join(", ", sites.Select(s => s.Diagnostic?.Code ?? "compiled")));
        var edits = new List<SiteReplacement>();
        Check(0, AdvancedTypeCatalog.Int4Range, SqlTypes.Int32, reversed: true);
        Check(1, AdvancedTypeCatalog.Int8Range, SqlTypes.Int64, reversed: false, negated: true);
        Check(4, AdvancedTypeCatalog.Int4Range, SqlTypes.NullableInt32, reversed: false);
        Check(5, AdvancedTypeCatalog.Int8Range, SqlTypes.NullableInt64, reversed: false, negated: true);
        RewriteVerifier.Apply(compilation, edits);
        var sqlite = profiles.Single(p => p.Profile.Family == DatabaseFamily.Sqlite);
        var required = FluentFrontend.Analyze(compilation, tree, tree.FilePath, checksum, SqlPrecompilePolicy.Require,
            [sqlite with { Opportunistic = false }], catalog.Bindings, catalog.Matches, default);
        if (new[] { required[0], required[1], required[4], required[5] }.Any(site => site.Diagnostic?.Code != "ORMPC009" || site.Plan is not null))
            throw new InvalidOperationException("PostgreSQL membership must reject a required SQLite profile.");

        void Check<TRange,TElement>(int index, PostgresTypeDeclaration<TRange> declaration, SqlType<TElement> type, bool reversed, bool negated = false)
        {
            var plan = sites[index].Plan ?? throw new InvalidOperationException(sites[index].Diagnostic?.Message);
            var range = Sql.Param("range", declaration.Type);
            var value = Sql.Param("value", type);
            var predicate = Sql.RangeContains(declaration, declaration.Value(range), Sql.Value(value));
            var expected = Sql.Select(Sql.One()).Where(negated ? predicate.Not() : predicate);
            var postgres = profiles.Single(p => p.Profile.Family == DatabaseFamily.PostgreSql);
            var actual = plan.Variants.Single().Templates.Single().Value;
            ScalarExpressionCases.Compare(plan, postgres, expected);
            var occurrence = plan.BindingBoundaries.Single().Layouts[new(0, postgres.Name)].OccurrenceTokenMap;
            int[] expectedOrder = reversed ? [1, 0] : [0, 1];
            if (actual.Profile.Family != DatabaseFamily.PostgreSql || !occurrence.Select(x => x.SourceId).SequenceEqual(expectedOrder) ||
                !sites[index].RejectedProfiles.Select(p => p.Candidate.Profile.Family).Order().SequenceEqual(
                    new[] { DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb }.Order()))
                throw new InvalidOperationException("Range membership changed capture order or profile membership.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason))
                throw new InvalidOperationException(reason);
            edits.Add(edit);
        }
    }
}
