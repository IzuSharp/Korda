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
        VerifyStoredInputs(basis, profiles, directory);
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
        if (methods.Length != 189 || sites.Length != methods.Length)
            throw new InvalidOperationException("The compiler lost an original policy site.");
        foreach (var (method, site) in methods.Zip(sites))
        {
            string name = method.Identifier.ValueText;
            var literals = method.DescendantNodes().OfType<LiteralExpressionSyntax>().Where(l => l.IsKind(SyntaxKind.StringLiteralExpression));
            string? literal = literals.Select(l => l.Token.ValueText).SingleOrDefault(l =>
                l.StartsWith('$') || l.StartsWith("strict ", StringComparison.Ordinal) || l.StartsWith("lax ", StringComparison.Ordinal));
            Field<string> path = literal is null ? Sql.Value("$.items[0].v", SqlTypes.Text) : Sql.Literal(literal, SqlTypes.Text);
            var document = Sql.Value((JsonText?)JsonText.Parse("{}"));
            var templates = site.Plan?.Variants.Single().Templates ?? throw new InvalidOperationException(name + ": " + site.Diagnostic);
            foreach (var profile in candidates)
            {
                try
                {
                    string sentinel = name.Contains("DefaultOnError", StringComparison.Ordinal) ? "error" : "empty";
                    var jsonFallback = Sql.Value(Sql.JsonOrNull("\"" + sentinel + "\""));
                    string sql = name.StartsWith("Value", StringComparison.Ordinal)
                        ? Render(Sql.JsonValue(document, path).Returning(SqlTypes.NullableText), Sql.Value(sentinel, SqlTypes.NullableText))
                        : name.StartsWith("WrappedQuery", StringComparison.Ordinal)
                            ? Render(Sql.JsonQuery(document, path).Returning(Sql.GetDataType<JsonText?>()).WithUnconditionalWrapper(), jsonFallback)
                            : Render(Sql.JsonQuery(document, path).Returning(Sql.GetDataType<JsonText?>()).WithoutWrapper(), jsonFallback);
                    if (!templates.TryGetValue(profile.Name, out var compiled) || compiled.Sql != sql)
                        throw new InvalidOperationException($"{name} produced a different SQL template on {profile.Name}.");
                }
                catch (KordaOrmException error) when (error.Code is "KORM-DIALECT-001" or "KORM-DIALECT-002")
                {
                    if (literal is not null && profile.Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                        throw new InvalidOperationException($"{name}: supported fixed SQL/JSON path rejected by {profile.Name}.", error);
                    if (templates.ContainsKey(profile.Name) ||
                        !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name && p.Reason == error.Operation))
                        throw new InvalidOperationException($"{name} lost the ordinary {error.Operation} rejection on {profile.Name}.");
                }
                string Render<T>(Field<T> field, Field<T> fallback)
                {
                    var selected = name.Contains("NullOnEmpty", StringComparison.Ordinal) ? field.NullOnEmpty()
                        : name.Contains("ErrorOnEmpty", StringComparison.Ordinal) ? field.ErrorOnEmpty()
                        : name.Contains("NullOnError", StringComparison.Ordinal) ? field.NullOnError()
                        : name.Contains("ErrorOnError", StringComparison.Ordinal) ? field.ErrorOnError()
                        : name.Contains("DefaultOnEmpty", StringComparison.Ordinal) ? (name.StartsWith("Value", StringComparison.Ordinal) ? field.Default(fallback).OnEmpty() : field.DefaultOnEmpty(fallback))
                        : name.Contains("DefaultOnError", StringComparison.Ordinal) ? (name.StartsWith("Value", StringComparison.Ordinal) ? field.Default(fallback).OnError() : field.DefaultOnError(fallback))
                        : name.Contains("Returning", StringComparison.Ordinal) ? field
                        : throw new InvalidOperationException(name);
                    return SqlRenderer.Render(Sql.Select(selected), profile.Profile).Sql;
                }
            }
        }
    }
    private static void VerifyStoredInputs(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles, string directory)
    {
        string file = Path.Combine(directory, "CompiledColumnPath.cs");
        var source = SourceText.From("using System;\n" + File.ReadAllText(file), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: file);
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, file, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        var methods = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToArray();
        if (sites.Length != 3 || methods.Length != 3)
            throw new InvalidOperationException("Each stored document/selector pair needs its original terminal.");
        foreach (var (method, site) in methods.Zip(sites))
        {
            string name = method.Identifier.ValueText;
            var table = Table.Define(Sql.Name("korda_path_rows")).As("r");
            var payload = name == "WithDocument" ? Sql.Value((JsonText?)JsonText.Parse("{}")) :
                table.Column("payload", Sql.GetDataType<JsonText?>());
            var path = name == "WithPath" ? Sql.Value("$.v", SqlTypes.Text) : table.Column("selector", SqlTypes.Text);
            var query = Sql.Select(Sql.JsonValue(payload, path).Returning(SqlTypes.NullableText).NullOnError()).From(table);
            var templates = site.Plan?.Variants.Single().Templates ?? throw new InvalidOperationException(name + ": " + site.Diagnostic);
            foreach (var profile in profiles)
            {
                string expected = SqlRenderer.Render(query, profile.Profile).Sql;
                if (!templates.TryGetValue(profile.Name, out var template) || template.Sql != expected)
                    throw new InvalidOperationException($"{name} lost its scoped SQL on {profile.Name}.");
            }
        }
    }

}
