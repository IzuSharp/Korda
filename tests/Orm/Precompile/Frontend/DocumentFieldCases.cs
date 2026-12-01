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

internal static class DocumentFieldCases
{
    private sealed record Ordinary(string Id, string Sql, SqlTypeDescriptor[] Parameters);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<(string Source, Func<SqlProfile, Ordinary> Render)>();
        void Add<T>(string source, Field<T> field)
        {
            cases.Add((source, profile =>
            {
                var template = SqlRenderer.Render(Sql.Select(field), profile);
                return new(template.Id.ToString(), template.Sql, [.. template.Parameters.Select(p => p.Type)]);
            }));
        }

        var text = Sql.Value("key", SqlTypes.Text);
        JsonText json = Sql.Json("[1,2]");
        JsonbText jsonb = Sql.Jsonb("[1,2]");
        var j = Sql.Value(json);
        var b = Sql.Value(jsonb);
        var n = Sql.Value((JsonText?)null);
        var nb = Sql.Value((JsonbText?)null);
        Add("Sql.Value(j)", j);
        Add("Sql.Value(n)", n);
        Add("Sql.Value(b)", b);
        Add("Sql.Value(nb)", nb);
        Add("Sql.JsonArrayLength(j)", Sql.JsonArrayLength(json));
        Add("Sql.JsonArrayLength(Sql.Value(j))", Sql.JsonArrayLength(j));
        Add("Sql.JsonArrayLength(Sql.Value(n))", Sql.JsonArrayLength(n));
        Add("Sql.JsonbArrayLength(b)", Sql.JsonbArrayLength(jsonb));
        Add("Sql.JsonbArrayLength(Sql.Value(b))", Sql.JsonbArrayLength(b));
        Add("Sql.JsonbArrayLength(Sql.Value(nb))", Sql.JsonbArrayLength(nb));

        void TextOperands(string function, string document, string role, Condition captured, Condition child)
        {
            // Reversing named arguments changes their C# evaluation order only.
            Add($"Sql.Field(Sql.{function}({role}: key, document: {document}))", Sql.Field(captured));
            Add($"Sql.Field(Sql.{function}({document}, Sql.Value(key, SqlTypes.Text)))", Sql.Field(child));
        }

        TextOperands("JsonExists", "Sql.Value(j)", "path", Sql.JsonExists(j, "key"), Sql.JsonExists(j, text));
        TextOperands("JsonExists", "Sql.Value(n)", "path", Sql.JsonExists(n, "key"), Sql.JsonExists(n, text));
        TextOperands("JsonbExists", "Sql.Value(b)", "path", Sql.JsonbExists(b, "key"), Sql.JsonbExists(b, text));
        TextOperands("JsonbExists", "Sql.Value(nb)", "path", Sql.JsonbExists(nb, "key"), Sql.JsonbExists(nb, text));
        TextOperands("JsonKeyExists", "j", "key", Sql.JsonKeyExists(json, "key"), Sql.JsonKeyExists(json, text));
        TextOperands("JsonKeyExists", "Sql.Value(j)", "key", Sql.JsonKeyExists(j, "key"), Sql.JsonKeyExists(j, text));
        TextOperands("JsonKeyExists", "Sql.Value(n)", "key", Sql.JsonKeyExists(n, "key"), Sql.JsonKeyExists(n, text));
        TextOperands("JsonbKeyExists", "b", "key", Sql.JsonbKeyExists(jsonb, "key"), Sql.JsonbKeyExists(jsonb, text));
        TextOperands("JsonbKeyExists", "Sql.Value(b)", "key", Sql.JsonbKeyExists(b, "key"), Sql.JsonbKeyExists(b, text));
        TextOperands("JsonbKeyExists", "Sql.Value(nb)", "key", Sql.JsonbKeyExists(nb, "key"), Sql.JsonbKeyExists(nb, text));

        var methods = cases.Select((c, i) => $"object S{i}(OrmSession s, JsonText j, JsonText? n, JsonbText b, JsonbText? nb, string key) => Sql.Select({c.Source}).Single(s);");
        var textSource = SourceText.From("using Korda.Orm; using Korda.Orm.Execution; class Doc {" + string.Join("\n", methods) + "}",
            Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(textSource, path: Path.GetFullPath("DocumentFields.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidOperationException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var selected = profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(textSource.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, selected, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count) throw new InvalidOperationException("The compiler lost a document overload.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, example) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidOperationException(example.Source + ": " + site.Diagnostic?.Message);
            var frozen = plan.Variants.Single().Templates;
            foreach (var profile in selected)
            {
                Ordinary ordinary;
                try { ordinary = example.Render(profile.Profile); }
                catch (KordaOrmException error) when (error.Code is "KORM-DIALECT-001" or "KORM-DIALECT-002" or "KORM-DIALECT-004")
                {
                    if (frozen.ContainsKey(profile.Name) || !site.RejectedProfiles.Any(p => p.Candidate.Name == profile.Name))
                        throw new InvalidOperationException($"{profile.Name} accepted an unavailable document operation: {example.Source}");
                    continue;
                }
                if (!frozen.TryGetValue(profile.Name, out var actual) || actual.TemplateId.ToString() != ordinary.Id ||
                    actual.Sql != ordinary.Sql || !actual.Parameters.Select(p => p.Type).SequenceEqual(ordinary.Parameters))
                    throw new InvalidOperationException($"{profile.Name} changed the document SQL, identity or parameter order: {example.Source}");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason))
                throw new InvalidOperationException($"Could not emit {example.Source}: {reason}");
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
