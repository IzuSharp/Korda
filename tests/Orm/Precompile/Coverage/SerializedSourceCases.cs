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

internal static class SerializedSourceCases
{
    internal static void Verify(string directory, CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(directory, "SerializedSources.cs");
        var expected = File.ReadLines(Path.Combine(directory, "SerializedSources.ids")).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var receivers = new HashSet<string>(StringComparer.Ordinal);
        var source = SourceText.From(File.ReadAllText(path), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        var model = compilation.GetSemanticModel(tree);
        ImmutableArray<ProfileCandidate> profiles = [new("pg", PostgreSqlProfile.Create(), "serialized"),
            new("sq", SqliteProfile.Create(), "serialized"), new("my", MySqlProfile.Create(0), "serialized"),
            new("ma", MariaDbProfile.Create(0), "serialized")];
        var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 40 || sites.Count(site => site.Site.Policy == SqlPrecompilePolicy.Off) != 20)
            throw new InvalidDataException("Missing compiled or ordinary serialized-value source cases.");
        foreach (var site in sites.Where(site => site.Site.Policy != SqlPrecompilePolicy.Off))
        {
            var variants = site.Plan?.Variants.Single().Templates ?? throw new InvalidDataException(site.Diagnostic?.ToString());
            if (profiles.Any(profile => !variants.ContainsKey(profile.Name)))
                throw new InvalidDataException("One of the serialised literal's driver-free profiles is missing.");
            var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First();
            foreach (var operand in method.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                var symbol = model.GetSymbolInfo(operand).Symbol;
                var original = symbol switch { IPropertySymbol property => property.GetMethod, IMethodSymbol function => function, _ => null };
                if (original?.OriginalDefinition.GetDocumentationCommentId() is not { } id || !expected.Contains(id)) continue;
                var binding = catalog.Bindings.Single(b => b.DocumentationId == id);
                if (!catalog.Matches(original.OriginalDefinition, binding)) throw new InvalidDataException("Incorrect member " + id);
                if (original.Name == "get_Data") receivers.Add(model.GetTypeInfo(operand.Expression).Type!.Name);
                seen.Add(id);
            }
        }
        if (!seen.SetEquals(expected) || !receivers.SetEquals(["SqlDecfloat", "SqlGeometry", "SqlGeography"]))
            throw new InvalidDataException("Missing declaration or Data receiver: " + string.Join(", ", expected.Except(seen)) +
                "; observed Data on " + string.Join(", ", receivers));
    }
}
