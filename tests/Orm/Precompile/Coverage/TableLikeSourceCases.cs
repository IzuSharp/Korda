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

internal static class TableLikeSourceCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(directory, "TableLikeMultisets.cs");
        var expected = File.ReadLines(Path.Combine(directory, "TableLikeMultisets.ids")).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        const string negative = """
            internal static class TableLikeAliasControls
            {
                internal static SourceBag Dynamic(string alias, OrmSession s) =>
                    Sql.Select(Sql.Project<SourceBag>(Sql.Select(Sql.One()).AsMultiset(alias))).Single(s);
                internal static SourceBag WrongMember(OrmSession s) =>
                    Sql.Select(Sql.Project<SourceBag>(Sql.Select(Sql.One()).AsMultiset("other"))).Single(s);
            }
            """;
        var source = SourceText.From(File.ReadAllText(path) + negative, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var model = compilation.GetSemanticModel(tree);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "table-multiset"),
            new("sq", SqliteProfile.Create(), "table-multiset"), new("my", MySqlProfile.Create(0), "table-multiset"),
            new("ma", MariaDbProfile.Create(0), "table-multiset")];
        var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 22 || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != 10)
            throw new InvalidDataException("Expected two spellings of five pinned table-like operations and two negative controls.");
        foreach (var site in sites.Where(s => s.Site.Policy != SqlPrecompilePolicy.Off))
        {
            var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First();
            var name = method.Identifier.ValueText;
            if (name is "Dynamic" or "WrongMember")
            {
                if (site.Plan is not null || site.Diagnostic?.Code != (name == "Dynamic" ? "ORMPC004" : "ORMPC014"))
                    throw new InvalidDataException($"Incorrect multiset alias diagnostic for {name}: {site.Diagnostic}");
                continue;
            }
            if (site.Plan?.Variants.Single().Templates.Count != profiles.Length)
                throw new InvalidDataException($"Missing multiset template for {name}: {site.Diagnostic}");
            var target = method.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Select(c => model.GetSymbolInfo(c).Symbol).OfType<IMethodSymbol>()
                .Select(m => (m.ReducedFrom ?? m).OriginalDefinition)
                .Single(m => m.Name is nameof(Sql.Multiset) or nameof(Sql.AsMultiset));
            string id = target.GetDocumentationCommentId()!;
            var binding = catalog.Bindings.Single(b => b.DocumentationId == id);
            if (!catalog.Matches(target, binding) || binding.OperationId != "nested.multiset" || !seen.Add(id))
                throw new InvalidDataException("Incorrect or repeated table-like multiset overload " + id);
        }
        if (!seen.SetEquals(expected)) throw new InvalidDataException("Table-like multiset overloads differ from the pinned mappings.");
    }
}
