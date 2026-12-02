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

internal static class GenerateSeriesCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; class App {\n");
        var queries = new List<(Query<int> Query, int Captures)>();
        string[] names = ["start", "end", "step"];
        int[] bounds = [3, 9, 2];
        foreach (int degree in new[] { 2, 3 })
        {
            for (int mask = 1; mask < 1 << degree; mask++)
            {
                var arguments = new string[degree];
                var fields = new Field<int>[degree];
                int captures = 0;
                for (int i = 0; i < degree; i++)
                {
                    bool raw = (mask & (1 << i)) != 0;
                    if (raw) captures++;
                    arguments[i] = names[i] + ": " + (raw ? names[i] : $"Sql.Literal({bounds[i]})");
                    fields[i] = raw ? Sql.Value(bounds[i]) : Sql.Literal(bounds[i]);
                }
                // Named arguments are deliberately evaluated in reverse parameter order.
                string call = "Sql.GenerateSeries(" + string.Join(", ", arguments.Reverse()) + ")";
                source.AppendLine($"int Series{degree}_{mask}(int start, int end, int step, OrmSession session) => Sql.Select(Sql.One()).From({call}).First(session);");
                var series = degree == 2 ? Sql.GenerateSeries(fields[0], fields[1]) : Sql.GenerateSeries(fields[0], fields[1], fields[2]);
                queries.Add((Sql.Select(Sql.One()).From(series), captures));
            }
        }
        source.AppendLine("""
            int Last(int start, int end, int step, OrmSession session) =>
                Sql.Select(Sql.GenerateSeries(step: step, end: end, start: start).GetStep()!).Single(session);
            int Opaque(Field<int> start, int end, OrmSession session) =>
                Sql.Select(Sql.One()).From(Sql.GenerateSeries(start, end)).First(session);
            }
            """);
        queries.Add((Sql.Select(Sql.GenerateSeries(3, 9, 2).GetStep()!), 3));
        var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("GenerateSeries.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var bindings = catalog.Bindings.Where(b => b.OperationId == "relation.generate-series").ToArray();
        if (bindings.Length != 12 || bindings.Any(b => b.AvailabilityId != (b.ParameterRoles.Length == 2 ? "unit-step" : "default")))
            throw new InvalidDataException("Every series signature must resolve the availability of its actual step.");
        foreach (var profile in profiles)
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != queries.Count + 1 || sites[^1].Plan is not null || sites[^1].Diagnostic?.Code != "ORMPC004")
                throw new InvalidDataException($"Lost series boundary on {profile.Name}: {sites.Length} sites, {sites.LastOrDefault()?.Diagnostic}.");
            var edits = new List<SiteReplacement>();
            for (int i = 0; i < queries.Count; i++)
            {
                var (query, count) = queries[i];
                var plan = sites[i].Plan ?? throw new InvalidDataException($"Series {i} on {profile.Name}: {sites[i].Diagnostic}");
                var ordinary = SqlRenderer.Render(query, profile.Profile);
                var template = plan.Variants.Single().Templates.Single().Value;
                if (template.Sql != ordinary.Sql || !template.Parameters.Select(p => p.Type).SequenceEqual(ordinary.Parameters.Select(p => p.Type)) ||
                    plan.Captures.Length != count) throw new InvalidDataException($"Lost series bounds at {i} on {profile.Name}.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
