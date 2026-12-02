using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class UnavailableSyntaxCases
{
    internal static void Verify(CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            static class SyntaxBoundary
            {
                static int Control(OrmSession session) => Sql.Select(Sql.One()).Single(session);
                static int Pivot(OrmSession session) => Sql.Select(Sql.Pivot(Sql.One())).Single(session);
                static int Unpivot(OrmSession session) => Sql.Select(Sql.Unpivot(Sql.One())).Single(session);
                static int Pattern(OrmSession session) => Sql.Select(Sql.MatchRecognize(Sql.One())).Single(session);
                static int Conversion(OrmSession session) => Sql.Select(Sql.ConvertDateTime(Sql.One())).Single(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "UnavailableSyntax.cs");
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        string[] names = ["Pivot", "Unpivot", "MatchRecognize", "ConvertDateTime"];
        var root = tree.GetRoot();
        if (errors.Length != names.Length || errors.Any(d => d.Id != "CS0117") ||
            !errors.Select(d => root.FindToken(d.Location.SourceSpan.Start).ValueText).ToHashSet().SetEquals(names))
            throw new InvalidDataException("The source-boundary probes must each bind to their original missing SQL member.");
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [new("pg", PostgreSqlProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default);
        var compiled = sites.Where(site => site.Plan is not null)
            .Select(site => site.Site.Root.Syntax.FirstAncestorOrSelf<MethodDeclarationSyntax>()!.Identifier.ValueText);
        if (!compiled.SequenceEqual(["Control"])) throw new InvalidDataException("A source boundary received a typed SQL plan.");
    }
}
