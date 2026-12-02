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

internal static partial class ArrayQueryCases
{
    internal static void VerifyAggregateSeparators(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string[] names = [nameof(Sql.ListAgg), nameof(Sql.ListAggDistinct), nameof(Sql.StringAgg), nameof(Sql.StringAggDistinct),
            nameof(Sql.GroupConcat), nameof(Sql.GroupConcatDistinct), nameof(Sql.BinaryListAgg), nameof(Sql.BinaryListAggDistinct),
            nameof(AggregateModifierOperations.Separator)];
        var catalog = MethodBindingCatalog.Core;
        var remaining = catalog.Bindings.Where(b => b.ResultRuleId is "aggregate.captured-separator" or "aggregate.separator-parameter")
            .Select(b => b.DocumentationId).ToHashSet(StringComparer.Ordinal);
        foreach (var profile in profiles)
        {
            string factory = profile.Profile.Family switch
            {
                DatabaseFamily.PostgreSql => "PostgreSqlProfile.Create()", DatabaseFamily.Sqlite => "SqliteProfile.Create()",
                DatabaseFamily.MySql => "MySqlProfile.Create(0)", _ => "MariaDbProfile.Create(0)"
            };
            var source = new StringBuilder("#nullable enable\nusing Korda.Orm; using Korda.Orm.Execution; class App {\n");
            foreach (string name in names)
            {
                bool binary = name.StartsWith("Binary", StringComparison.Ordinal);
                string carrier = binary ? "byte[]" : "string";
                string sqlType = binary ? "SqlTypes.Binary" : "SqlTypes.Text";
                string Query(string arg) => name == "Separator"
                    ? $"Sql.Select(Sql.GroupConcat(Sql.Literal(\"v\")).Separator({arg}))"
                    : $"Sql.Select(Sql.{name}(Sql.Literal(\"v\"), {arg}))";
                source.AppendLine($"{carrier}? {name}Raw({carrier} value, OrmSession session) => {Query("value")}.Single(session);");
                source.AppendLine($$"""
                    {{carrier}}? {{name}}Param({{carrier}} value, OrmSession session) {
                        var delimiter = Sql.Param("delimiter", {{sqlType}});
                        return SqlRenderer.Render({{Query("delimiter")}}, {{factory}}).Bind(ParameterValues.Empty.With(delimiter, value)).Single(session);
                    }
                    """);
            }
            source.Append('}');
            var text = SourceText.From(source.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("AggregateSeparators.cs"));
            var compilation = basis.AddSyntaxTrees(tree);
            var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [profile], catalog.Bindings, catalog.Matches, default)
                .Where(s => s.Site.Root is Microsoft.CodeAnalysis.Operations.IInvocationOperation { TargetMethod.Name: "Single" }).ToArray();
            if (sites.Length != names.Length * 2) throw new InvalidDataException($"Expected {names.Length * 2} aggregate separator sites on {profile.Name}, found {sites.Length}: " + string.Join("\n", sites.Select(s => $"{s.Site.Root.Syntax}: {s.Diagnostic}")));
            var edits = new List<SiteReplacement>();
            var model = compilation.GetSemanticModel(tree);
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                bool handle = i % 2 != 0;
                string name = names[i / 2];
                var value = Sql.Literal("v");
                var textSeparator = handle ? Sql.Value(Sql.Param("delimiter", SqlTypes.Text)) : Sql.Value(";");
                var bytes = handle ? Sql.Value(Sql.Param("delimiter", SqlTypes.Binary)) : Sql.Value(new byte[] { 0, 255 });
                try
                {
                    Rendered expected = name switch
                    {
                        nameof(Sql.ListAgg) => Render(Sql.ListAgg(value, textSeparator)),
                        nameof(Sql.ListAggDistinct) => Render(Sql.ListAggDistinct(value, textSeparator)),
                        nameof(Sql.StringAgg) => Render(Sql.StringAgg(value, textSeparator)),
                        nameof(Sql.StringAggDistinct) => Render(Sql.StringAggDistinct(value, textSeparator)),
                        nameof(Sql.GroupConcat) => Render(Sql.GroupConcat(value, textSeparator)),
                        nameof(Sql.GroupConcatDistinct) => Render(Sql.GroupConcatDistinct(value, textSeparator)),
                        nameof(Sql.BinaryListAgg) => Render(Sql.BinaryListAgg(value, bytes)),
                        nameof(Sql.BinaryListAggDistinct) => Render(Sql.BinaryListAggDistinct(value, bytes)),
                        _ => Render(Sql.GroupConcat(value).Separator(textSeparator))
                    };
                    var plan = site.Plan ?? throw new InvalidDataException($"{name} ({handle}) on {profile.Name}: {site.Diagnostic}");
                    var template = plan.Variants.Single().Templates.Single().Value;
                    if (template.Sql != expected.Sql || template.Result is null || !template.Result.Columns.SequenceEqual(expected.Shape.Columns) ||
                        !Occurrences(template.Parameters).SequenceEqual(Occurrences(expected.Parameters)))
                        throw new InvalidDataException($"{name} lost its SQL, physical result descriptor or bound separator on {profile.Name}.");
                    foreach (var call in site.Site.Root.Syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                        if (model.GetSymbolInfo(call).Symbol is IMethodSymbol method)
                            remaining.Remove((method.ReducedFrom ?? method).OriginalDefinition.GetDocumentationCommentId()!);
                    if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
                    edits.Add(edit);
                }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-001")
                {
                    if (site.Plan is not null || site.Diagnostic?.Code != "ORMPC009")
                        throw new InvalidDataException($"{name} should preserve {error.Operation} on {profile.Name}: {site.Diagnostic}");
                }

                Rendered Render<T>(Field<T> expression)
                {
                    var query = SqlRenderer.Render(Sql.Select(expression), profile.Profile);
                    return new(query.Id, query.Sql, query.Result, query.Parameters);
                }
            }
            RewriteVerifier.Apply(compilation, edits);
        }
        if (remaining.Count != 0) throw new InvalidDataException("Unverified separators: " + string.Join(", ", remaining.Order()));
    }
}
