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

internal static class TableSamplingCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] methods = [nameof(TableSampling.TableSample), nameof(TableSampling.TableSampleBernoulli), nameof(TableSampling.TableSampleSystem)];
        string[] types = ["long", "double", "decimal"];
        var source = new StringBuilder("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class App {\n");
        foreach (var method in methods)
            foreach (var type in types)
                source.AppendLine($$"""
                    int {{method}}{{type}}({{type}} size, OrmSession session) {
                        var t = Table.Define(Sql.Name("samples"));
                        return Sql.Select(t.Column("n", SqlTypes.Int32)).From(t.{{method}}(size)).Single(session);
                    }
                    """);
        source.AppendLine("""
            int WithSeed(int seed, OrmSession session) {
                var t = Table.Define(Sql.Name("samples"));
                return Sql.Select(t.Column("n",SqlTypes.Int32)).From(t.TableSample(Sql.Literal(100)).Repeatable(seed)).Single(session);
            }
            int StaticNamed(long value, OrmSession session) =>
                Sql.Select(Sql.One()).From(TableSampling.TableSampleBernoulli(size: value, table: Table.Define(Sql.Name("samples")))).Single(session);
            long Size(long value, OrmSession session) {
                var t = Table.Define(Sql.Name("samples"));
                return Sql.Select(t.TableSampleSystem(value).GetSize().AsField(SqlTypes.Int64)).Single(session);
            }
            int Seed(int value, OrmSession session) {
                var t = Table.Define(Sql.Name("samples"));
                return Sql.Select(t.TableSample(Sql.Literal(45)).Repeatable(value).GetSeed()!.AsField(SqlTypes.Int32)).Single(session);
            }
            int Closed(OrmSession session) {
                var t = Table.Define(Sql.Name("samples"));
                return Sql.Select(t.TableSample(Sql.Literal(83)).GetSize().AsField(SqlTypes.Int32)).Single(session);
            }
            int Both(long size, int seed, OrmSession session) {
                var t = Table.Define(Sql.Name("samples"));
                return Sql.Select(t.Column("n", SqlTypes.Int32)).From(t.TableSampleSystem(size).Repeatable(seed)).Single(session);
            }
            int NamedBoth(decimal size, int seed, OrmSession session) =>
                Sql.Select(Sql.One()).From(TableSampling.TableSampleBernoulli(size: size, table: Table.Define(Sql.Name("samples")))
                    .Repeatable(seed)).Single(session);
            int Extract(double size, int seed, OrmSession session) {
                var t = Table.Define(Sql.Name("samples"));
                return Sql.Select(t.TableSample(size).Repeatable(seed).GetSeed()!.AsField(SqlTypes.Int32)).Single(session);
            }
            int Unknown(TableLike t, long value, OrmSession session) => Sql.Select(Sql.One()).From(t.TableSample(value)).Single(session);
            }
            """);
        var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("TableSampling.cs"));
        var compilation = basis.WithOptions(basis.Options.WithSpecificDiagnosticOptions(
            basis.Options.SpecificDiagnosticOptions.SetItem("CS8602", ReportDiagnostic.Error))).AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        foreach (var profile in profiles)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 18) throw new InvalidDataException("Unexpected sampling site count " + sites.Length);
            var table = Table.Define(Sql.Name("samples"));
            var field = table.Column("n", SqlTypes.Int32);
            var edits = new List<SiteReplacement>();
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                if (i == 17)
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC004") throw new InvalidDataException("Opaque sample table accepted.");
                    continue;
                }
                IField Size() => (i % 3) switch { 0 => Sql.Value(25L), 1 => Sql.Value(25d), _ => Sql.Value(25m) };
                Query<int> Sample() => i switch {
                    < 3 => Sql.Select(field).From(table.TableSample(Size())),
                    < 6 => Sql.Select(field).From(table.TableSampleBernoulli(Size())),
                    < 9 => Sql.Select(field).From(table.TableSampleSystem(Size())),
                    9 => Sql.Select(field).From(table.TableSample(Sql.Literal(100)).Repeatable(7)),
                    10 => Sql.Select(Sql.One()).From(TableSampling.TableSampleBernoulli(size: 25L, table: table)),
                    14 => Sql.Select(field).From(table.TableSampleSystem(25L).Repeatable(7)),
                    15 => Sql.Select(Sql.One()).From(TableSampling.TableSampleBernoulli(size: 100m, table: table).Repeatable(17)),
                    16 => Sql.Select(table.TableSample(25d).Repeatable(19).GetSeed()!.AsField(SqlTypes.Int32)),
                    12 => Sql.Select(table.TableSample(Sql.Literal(45)).Repeatable(95).GetSeed()!.AsField(SqlTypes.Int32)),
                    _ => Sql.Select(table.TableSample(Sql.Literal(83)).GetSize().AsField(SqlTypes.Int32))
                };
                try
                {
                    (string sql, ImmutableArray<ParameterOccurrence> parameters) = i == 11
                        ? Render(Sql.Select(table.TableSampleSystem(25L).GetSize().AsField(SqlTypes.Int64))) : Render(Sample());
                    var plan = site.Plan ?? throw new InvalidDataException($"Sample {i} on {profile.Name}: {site.Diagnostic}");
                    var template = plan.Variants.Single().Templates.Single().Value;
                    if (sql != template.Sql || !parameters.Select(p => p.Type).SequenceEqual(template.Parameters.Select(p => p.Type)) ||
                        plan.Captures.Length != (i == 13 ? 0 : i >= 14 ? 2 : 1)) throw new InvalidDataException($"Lost sample input {i} on {profile.Name}.");
                    if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
                    edits.Add(edit);
                }
                catch (KordaOrmException rejection) when (rejection.Code == "KORM-DIALECT-001")
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC009")
                        throw new InvalidDataException($"Sample {i} lost {rejection.Operation} on {profile.Name}: {site.Diagnostic}");
                }
            }
            RewriteVerifier.Apply(compilation, edits);
            (string, ImmutableArray<ParameterOccurrence>) Render<T>(Query<T> query)
            {
                var template = SqlRenderer.Render(query, profile.Profile);
                return (template.Sql, template.Parameters);
            }
        }
    }
}
