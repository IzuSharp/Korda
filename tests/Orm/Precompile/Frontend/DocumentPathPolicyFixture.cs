using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class DocumentPathPolicyFixture
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string directory)
    {
        string file = Path.Combine(directory, "CompiledPathPolicies.cs");
        var source = SourceText.From("using System;\n" + File.ReadAllText(file), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: file);
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.ToString())));
        var candidates = profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, file, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, candidates, catalog.Bindings, catalog.Matches, default);
        var methods = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        if (methods.Length != 108 || sites.Length != methods.Length)
            throw new InvalidOperationException("The compiler lost an original policy site.");
        foreach (var (method, site) in methods.Zip(sites))
        {
            string name = method.Identifier.ValueText;
            var literals = method.DescendantNodes().OfType<LiteralExpressionSyntax>().Where(l => l.IsKind(SyntaxKind.StringLiteralExpression));
            string? literal = literals.SingleOrDefault()?.Token.ValueText;
            Field<string> path = literal is null ? Sql.Value("$.items[0].v", SqlTypes.Text) : Sql.Literal(literal, SqlTypes.Text);
            var document = Sql.Value((JsonText?)JsonText.Parse("{}"));
            var templates = site.Plan?.Variants.Single().Templates ?? throw new InvalidOperationException(name + ": " + site.Diagnostic);
            foreach (var profile in candidates)
            {
                try
                {
                    string sql = name.StartsWith("Value", StringComparison.Ordinal)
                        ? Render(Sql.JsonValue(document, path).Returning(SqlTypes.NullableText))
                        : name.StartsWith("WrappedQuery", StringComparison.Ordinal)
                            ? Render(Sql.JsonQuery(document, path).Returning(Sql.GetDataType<JsonText?>()).WithUnconditionalWrapper())
                            : Render(Sql.JsonQuery(document, path).Returning(Sql.GetDataType<JsonText?>()).WithoutWrapper());
                    if (!templates.TryGetValue(profile.Name, out var compiled) || compiled.Sql != sql)
                        throw new InvalidOperationException($"{name} produced a different SQL template on {profile.Name}.");
                }
                catch (KordaOrmException error) when (error.Code is "KORM-DIALECT-001" or "KORM-DIALECT-002")
                {
                    if (templates.ContainsKey(profile.Name) ||
                        !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name && p.Reason == error.Operation))
                        throw new InvalidOperationException($"{name} lost the ordinary {error.Operation} rejection on {profile.Name}.");
                }
                string Render<T>(Field<T> field)
                {
                    var selected = name.Contains("NullOnEmpty", StringComparison.Ordinal) ? field.NullOnEmpty()
                        : name.Contains("ErrorOnEmpty", StringComparison.Ordinal) ? field.ErrorOnEmpty()
                        : name.Contains("NullOnError", StringComparison.Ordinal) ? field.NullOnError()
                        : name.Contains("ErrorOnError", StringComparison.Ordinal) ? field.ErrorOnError()
                        : throw new InvalidOperationException(name);
                    return SqlRenderer.Render(Sql.Select(selected), profile.Profile).Sql;
                }
            }
        }
    }
}
