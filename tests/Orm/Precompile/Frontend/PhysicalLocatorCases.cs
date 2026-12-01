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

internal static class PhysicalLocatorCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            class App {
                SqlTupleId Tid(OrmSession s) {
                    var heap = Table.Define(Sql.Name("kept"));
                    return Sql.Select(heap.WithPostgresHeap().RowId(SqlTypes.TupleId)).From(heap.WithPostgresHeap()).Single(s);
                }
                SqlTupleId MoveTid(OrmSession s) {
                    var a = Table.Define(Sql.Name("original")).WithPostgresHeap();
                    var b = Table.Define(Sql.Name("kept")).WithPostgresHeap();
                    return Sql.Select(a.PostgresTupleId(SqlTypes.TupleId, "postgresql.tid.exact.v1").WithPostgresRowIdTable(b)).From(b).Single(s);
                }
                int Recover(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept")).WithPostgresHeap();
                    return Sql.Select(Sql.One()).From(a.PostgresTupleId(SqlTypes.Binary, "map.by.application").GetRowIdTable()).Single(s);
                }
                long Oid(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept"));
                    var oid = SqlTypes.Define<uint>(new(new("postgresql.oid"), typeof(uint), SqlNullability.NonNull, new()));
                    var b = a.WithColumns(a.Column("oid", oid));
                    return Sql.Select(PhysicalRowLocators.PostgresOid(b)).From(b).Single(s);
                }
                long Qualified(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept"));
                    var b = a.WithColumns(a.Column("n", SqlTypes.Int32));
                    return Sql.Select(b.WithSqliteRowId(true).RowId(SqlTypes.Int64)).From(b.WithSqliteRowId(true)).Single(s);
                }
                long Unqualified(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept"));
                    var b = a.WithColumns(a.Column("n", SqlTypes.Int32)).WithSqliteRowId(true);
                    return Sql.Select(PhysicalRowLocators.SqliteRowId(b)).From(b).Single(s);
                }
                long MoveRow(OrmSession s) {
                    var a = Table.Define(Sql.Name("original"));
                    var b = Table.Define(Sql.Name("kept"));
                    var old = a.WithColumns(a.Column("n", SqlTypes.Int32)).WithSqliteRowId(true);
                    var kept = b.WithColumns(b.Column("n", SqlTypes.Int32)).WithSqliteRowId(true);
                    return Sql.Select(old.RowId(SqlTypes.Int64).WithRowIdTable(kept)).From(kept).Single(s);
                }
                SqlTupleId MissingCodec(OrmSession s) {
                    var heap = Table.Define(Sql.Name("kept")).WithPostgresHeap();
                    return Sql.Select(heap.PostgresTupleId(SqlTypes.TupleId, "unregistered.tid")).From(heap).Single(s);
                }
                long NoRow(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept"));
                    return Sql.Select(a.WithColumns(a.Column("n", SqlTypes.Int32)).WithSqliteRowId(false).RowId(SqlTypes.Int64)).From(a).Single(s);
                }
                long Shadow(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept"));
                    return Sql.Select(PhysicalRowLocators.SqliteRowId(a.WithColumns(a.Column("_rOwId_", SqlTypes.Int32)).WithSqliteRowId(true))).From(a).Single(s);
                }
                SqlTupleId Unknown(OrmSession s, Table other) =>
                    Sql.Select(other.RowId(SqlTypes.TupleId)).From(other).Single(s);
                long WrongOid(OrmSession s) {
                    var a = Table.Define(Sql.Name("kept"));
                    return Sql.Select(PhysicalRowLocators.PostgresOid(a.WithColumns(a.Column("oid", SqlTypes.Int32)))).From(a).Single(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("PhysicalLocators.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        foreach (var profile in profiles)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 12) throw new InvalidDataException($"Unexpected locator sites: {sites.Length}");
            var keep = Table.Define(Sql.Name("kept"));
            var old = Table.Define(Sql.Name("original"));
            var other = old.WithColumns(old.Column("n", SqlTypes.Int32)).WithSqliteRowId(true);
            var sqlite = keep.WithColumns(keep.Column("n", SqlTypes.Int32)).WithSqliteRowId(true);
            var heap = keep.WithPostgresHeap();
            var oid = keep.WithColumns(keep.Column("oid", SqlTypes.Define<uint>(new(new("postgresql.oid"), typeof(uint), SqlNullability.NonNull, new()))));
            string Render<T>(Field<T> f, Table t) => SqlRenderer.Render(Sql.Select(f).From(t), profile.Profile).Sql;
            Func<string>[] ordinary = [
                () => Render(heap.RowId(SqlTypes.TupleId), heap),
                () => Render(old.WithPostgresHeap().PostgresTupleId(SqlTypes.TupleId, "postgresql.tid.exact.v1").WithPostgresRowIdTable(heap), heap),
                () => Render(Sql.One(), heap.PostgresTupleId(SqlTypes.Binary, "map.by.application").GetRowIdTable()),
                () => Render(PhysicalRowLocators.PostgresOid(oid), oid),
                () => Render(sqlite.RowId(SqlTypes.Int64), sqlite),
                () => Render(PhysicalRowLocators.SqliteRowId(sqlite), sqlite),
                () => Render(other.RowId(SqlTypes.Int64).WithRowIdTable(sqlite), sqlite)
            ];
            var edits = new List<SiteReplacement>();
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                string? diagnostic = i switch { 7 => "ORMPC009", 8 or 9 or 11 => "ORMPC008", 10 => "ORMPC004", _ => null };
                string? sql = null;
                if (i < ordinary.Length)
                {
                    try { sql = ordinary[i](); }
                    catch (KordaOrmException failure) when (failure.Code == "KORM-DIALECT-001") { diagnostic = "ORMPC009"; }
                }
                if (diagnostic is not null)
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != diagnostic)
                        throw new InvalidDataException($"Locator {i} on {profile.Name} expected {diagnostic}: {site.Diagnostic}");
                    continue;
                }
                var plan = site.Plan ?? throw new InvalidDataException($"Locator {i} on {profile.Name}: {site.Diagnostic}");
                var template = plan.Variants.Single().Templates.Single().Value;
                if (template.Sql != sql || !template.Parameters.IsEmpty) throw new InvalidDataException($"Locator {i} SQL: {template.Sql} vs {sql}");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
