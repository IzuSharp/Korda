using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class FrozenListChoiceCases
{
    internal static void Verify(CSharpCompilation basis, MethodBindingCatalog catalog)
    {
        const string source = """
            using System.Collections.Immutable;
            using Korda.Orm;
            using Korda.Orm.Compilation;
            using Korda.Orm.Execution;
            class Lists
            {
                bool? Unknown(bool which, ImmutableArray<CapturedParameter<int>> values, OrmSession session) =>
                    Sql.Select(Sql.Field(CompiledSqlValues.In(Sql.One(), which ? values : default))).Single(session);
                bool? Different(bool which, CapturedParameter<int> token, OrmSession session) =>
                    Sql.Select(Sql.Field(CompiledSqlValues.In(Sql.One(), which ? [token] : ImmutableArray<CapturedParameter<int>>.Empty))).Single(session);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ListChoices.cs"));
        var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree)
            .WithOptions(basis.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary));
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidDataException(error.ToString());
        foreach (var policy in new[] { SqlPrecompilePolicy.Require, SqlPrecompilePolicy.Auto })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, [new("sqlite", SqliteProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default);
            if (sites.Length != 2 || sites.Any(site => site.Plan is not null || site.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("An unknown or unequal successful list extent entered a fixed membership template.");
        }
    }
}
