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

internal static class TableFunctionOutputCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm; using Korda.Orm.Execution;
            class App {
                int Direct(OrmSession s) {
                    var t = Sql.GenerateSeries(Sql.Literal(-4), Sql.Literal(4), Sql.Literal(2));
                    return Sql.Select(t.Column("generate_series", SqlTypes.Int32)).From(t).First(s);
                }
                long Renamed(OrmSession s) {
                    var t = Sql.GenerateSeries(Sql.One(), Sql.Two()).WithOrdinality().As("series", "n", "pos");
                    return Sql.Select(t.Column("pos", SqlTypes.Int64)).From(t).First(s);
                }
                int Shape(OrmSession s) {
                    var t = Sql.GenerateSeries(Sql.One(), Sql.Two());
                    return SelectRelations.From(Sql.Select(Sql.One()), Sql.Fragment(SqliteProfile.Create(),
                        "(SELECT {0} AS generate_series)", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }),
                        "r", t.Shape).First(s);
                }
                string Each(OrmSession s) {
                    var t = Sql.JsonEach(Sql.JsonArray(Sql.One(), Sql.Two()));
                    return Sql.Select(t.Column("type", SqlTypes.Text)).From(t).First(s);
                }
                string Tree(OrmSession s) {
                    var t = Sql.JsonTree(Sql.Literal("[[3,4]]"), Sql.Literal("$[0]"));
                    return Sql.Select(t.Column("fullkey", SqlTypes.Text)).From(t).First(s);
                }
                int InvalidDocument(OrmSession s) => Sql.Select(Sql.One()).From(Sql.JsonEach(Sql.One())).First(s);
                int InvalidName(OrmSession s) {
                    var t = Sql.GenerateSeries(Sql.One(), Sql.Two());
                    return Sql.Select(t.Column("lost", SqlTypes.Int32)).From(t).First(s);
                }
                long InvalidType(OrmSession s) {
                    var t = Sql.GenerateSeries(Sql.One(), Sql.Two());
                    return Sql.Select(t.Column("generate_series", SqlTypes.Int64)).From(t).First(s);
                }
                int Opaque(TableFunction t, OrmSession s) =>
                    Sql.Select(t.Column("generate_series", SqlTypes.Int32)).From(t).First(s);
                int Reassigned(OrmSession s) {
                    var t = Sql.GenerateSeries(Sql.One(), Sql.Two());
                    t = Sql.GenerateSeries(Sql.Two(), Sql.One());
                    return Sql.Select(t.Column("generate_series", SqlTypes.Int32)).From(t).First(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("TableFunctionOutput.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var bindings = catalog.Bindings.Where(b => b.ResultRuleId == "relation.function-output" ||
            b.OperationId is "sqlite.json_each" or "sqlite.json_tree").ToArray();
        if (bindings.Length != 4 || bindings.Any(b => b.AvailabilityId != "default"))
            throw new InvalidDataException("A table function output or SQLite row source has no declared default availability.");
        foreach (var profile in profiles)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 10) throw new InvalidDataException("Unexpected function-output sites: " + sites.Length);
            var series = Sql.GenerateSeries(Sql.Literal(-4), Sql.Literal(4), Sql.Literal(2));
            var named = Sql.GenerateSeries(Sql.One(), Sql.Two()).WithOrdinality().As("series", "n", "pos");
            var each = Sql.JsonEach(Sql.JsonArray(Sql.One(), Sql.Two()));
            var treeRows = Sql.JsonTree(Sql.Literal("[[3,4]]"), Sql.Literal("$[0]"));
            var edits = new List<SiteReplacement>();
            for (int i = 0; i < sites.Length; i++)
            {
                if (i >= 5)
                {
                    var expected = i < 8 ? "ORMPC008" : "ORMPC004";
                    if (sites[i].Plan is not null || sites[i].Diagnostic?.Code != expected)
                        throw new InvalidDataException($"Invalid function output {i} on {profile.Name}: {sites[i].Diagnostic}");
                    continue;
                }
                string sql;
                try
                {
                    sql = i switch
                    {
                        0 => SqlRenderer.Render(Sql.Select(series.Column("generate_series", SqlTypes.Int32)).From(series), profile.Profile).Sql,
                        1 => SqlRenderer.Render(Sql.Select(named.Column("pos", SqlTypes.Int64)).From(named), profile.Profile).Sql,
                        3 => SqlRenderer.Render(Sql.Select(each.Column("type", SqlTypes.Text)).From(each), profile.Profile).Sql,
                        4 => SqlRenderer.Render(Sql.Select(treeRows.Column("fullkey", SqlTypes.Text)).From(treeRows), profile.Profile).Sql,
                        _ => SqlRenderer.Render(SelectRelations.From(Sql.Select(Sql.One()), Sql.Fragment(SqliteProfile.Create(),
                            "(SELECT {0} AS generate_series)", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }), "r", series.Shape), profile.Profile).Sql
                    };
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
                {
                    if (i is 3 or 4 && profile.Profile.Family == DatabaseFamily.Sqlite)
                        throw new InvalidDataException("SQLite rejected its native JSON table source.", e);
                    if (sites[i].Plan is not null || sites[i].Diagnostic?.Code != "ORMPC009") throw;
                    continue;
                }
                var plan = sites[i].Plan ?? throw new InvalidDataException($"Function output {i} on {profile.Name}: {sites[i].Diagnostic}");
                if (plan.Captures.Length != 0 || plan.Variants.Single().Templates.Single().Value.Sql != sql)
                    throw new InvalidDataException($"Wrong function output {i} on {profile.Name}.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
