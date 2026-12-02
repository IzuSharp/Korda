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
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class PercentileCases
{
    private static readonly string[] Methods = [nameof(Sql.PercentileCont), nameof(Sql.PercentileDisc), nameof(Sql.ApproxPercentileCont), nameof(Sql.ApproxPercentileDisc)];

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var catalog = MethodBindingCatalog.Core;
        var missing = catalog.Bindings.Where(b => b.ResultRuleId is "aggregate.percentile" or "aggregate.percentile-parameter" or "aggregate.captured-percentile")
            .Select(b => b.DocumentationId).ToHashSet(StringComparer.Ordinal);
        foreach (var profile in profiles)
        {
            string factory = profile.Profile.Family switch
            {
                DatabaseFamily.PostgreSql => "PostgreSqlProfile.Create()",
                DatabaseFamily.Sqlite => "SqliteProfile.Create()",
                DatabaseFamily.MySql => "MySqlProfile.Create(0)",
                _ => "MariaDbProfile.Create(0)"
            };
            var source = new StringBuilder("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class App {\n");
            foreach (var method in Methods)
            {
                string type = method.EndsWith("Cont", StringComparison.Ordinal) ? "double?" : "decimal?";
                string Query(string fraction) => $"Sql.Select(Sql.{method}({fraction}).WithinGroupOrderBy(Sql.Literal(23).Asc()))";
                source.AppendLine($"{type} {method}Field(OrmSession s) => {Query("Sql.Literal(0.5m)")}.Single(s);");
                source.AppendLine($"{type} {method}Raw(decimal fraction, OrmSession s) => {Query("fraction")}.Single(s);");
                source.AppendLine($$"""
                    {{type}} {{method}}Handle(decimal fraction, OrmSession s) {
                        var p = Sql.Param("fraction", SqlTypes.Decimal);
                        return SqlRenderer.Render({{Query("p")}}, {{factory}}).Bind(ParameterValues.Empty.With(p, fraction)).Single(s);
                    }
                    """);
            }
            source.AppendLine("double? FractionalOrder(OrmSession s) => Sql.Select(Sql.PercentileCont(Sql.Literal(0.5m)).WithinGroupOrderBy(Sql.Literal(12.75m).Asc())).Single(s);");
            source.AppendLine("decimal? Invalid(OrmSession s) => Sql.Select(Sql.PercentileDisc(Sql.Literal(-0.5m)).WithinGroupOrderBy(Sql.Literal(23).Asc())).Single(s); }");
            var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("OrderedPercentiles.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 14 || sites[^1].Diagnostic?.Code != "ORMPC008")
                throw new InvalidDataException($"Invalid percentile coordinate or site count: {string.Join(", ", sites.Select(s => s.Diagnostic?.Code))}");
            var edits = new List<SiteReplacement>();
            var model = compilation.GetSemanticModel(tree);
            for (int i = 0; i < 12; i++)
            {
                var site = sites[i];
                string method = Methods[i / 3];
                int form = i % 3;
                var param = Sql.Param("fraction", SqlTypes.Decimal);
                Field<decimal> value = form switch { 0 => Sql.Literal(0.5m), 1 => Sql.Value(0.5m), _ => Sql.Value(param) };
                (string Sql, ImmutableArray<ParameterOccurrence> Parameters) expected = method switch
                {
                    nameof(Sql.PercentileCont) => Expected(Sql.PercentileCont(value)),
                    nameof(Sql.PercentileDisc) => Expected(Sql.PercentileDisc(value)),
                    nameof(Sql.ApproxPercentileCont) => Expected(Sql.ApproxPercentileCont(value)),
                    _ => Expected(Sql.ApproxPercentileDisc(value))
                };
                var plan = site.Plan ?? throw new InvalidDataException($"{profile.Name}, {method}, form {form}: {site.Diagnostic}");
                var template = plan.Variants.Single().Templates.Single().Value;
                if (template.Sql != expected.Sql || !template.Parameters.Select(p => (p.Type, p.Constraint)).SequenceEqual(
                        expected.Parameters.Select(p => (p.Type, p.Constraint))) || plan.Captures.Length != (form == 1 ? 1 : 0) ||
                    plan.ExplicitInputs.Length != (form == 2 ? 1 : 0))
                    throw new InvalidDataException($"{method} lost a bound coordinate or physical occurrence on {profile.Name}.");
                foreach (var call in site.Site.Root.Syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol symbol)
                        missing.Remove((symbol.ReducedFrom ?? symbol).OriginalDefinition.GetDocumentationCommentId()!);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
                edits.Add(edit);

                (string, ImmutableArray<ParameterOccurrence>) Expected<T>(Field<T> statistic)
                {
                    var template = SqlRenderer.Render(Sql.Select(statistic.WithinGroupOrderBy(Sql.Literal(23).Asc())), profile.Profile);
                    return (template.Sql, template.Parameters);
                }
            }
            var fractional = sites[^2];
            try
            {
                var ordinary = SqlRenderer.Render(Sql.Select(Sql.PercentileCont(Sql.Literal(0.5m))
                    .WithinGroupOrderBy(Sql.Literal(12.75m).Asc())), profile.Profile);
                if (fractional.Plan?.Variants.Single().Templates.Single().Value.Sql != ordinary.Sql)
                    throw new InvalidDataException($"Fractional coordinate lost its ordinary SQL on {profile.Name}.");
                if (!CompiledSiteEmitter.TryEmit(compilation, fractional.Plan, out var replacement, out var reason))
                    throw new InvalidDataException(reason);
                edits.Add(replacement);
            }
            catch (KordaOrmException rejection) when (rejection.Code == "KORM-DIALECT-001" ||
                rejection is { Code: "KORM-TYPE-004", Operation: "Sqlite.Decimal" })
            {
                if (fractional.Plan is not null || fractional.Diagnostic?.Code != "ORMPC009")
                    throw new InvalidDataException($"Fractional coordinate should reject {profile.Name}: {fractional.Diagnostic}");
            }
            RewriteVerifier.Apply(compilation, edits);
        }
        if (missing.Count != 0) throw new InvalidDataException("Unverified ordered-set constructors: " + string.Join(", ", missing.Order()));
    }
}
