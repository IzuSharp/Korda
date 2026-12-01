using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class ExplicitBindingCases
{
    internal static void Verify(CSharpCompilation original, MethodBindingCatalog catalog)
    {
        const string text = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            static class Cases
            {
                static int Twice(OrmSession session)
                {
                    var slot = Sql.Param("input", SqlTypes.Int32);
                    var bound = SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create())
                        .Bind(ParameterValues.Empty.With(slot, 3));
                    var alias = bound;
                    return bound.First(session) + alias.First(session);
                }

                static int Reassigned(OrmSession session, Param<int> different)
                {
                    var slot = Sql.Param("input", SqlTypes.Int32);
                    slot = different;
                    return SqlRenderer.Render(Sql.Select(Sql.Value(slot)), SqliteProfile.Create())
                        .Bind(ParameterValues.Empty.With(slot, 3)).First(session);
                }
            }
            """;
        var source = SourceText.From(text, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(source, path: Path.GetFullPath("BindingProof.cs"));
        var compilation = original.RemoveAllSyntaxTrees().AddSyntaxTrees(tree)
            .WithOptions(original.Options.WithOutputKind(OutputKind.DynamicallyLinkedLibrary));
        var error = compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error);
        if (error != null) throw new Exception(error.ToString());
        foreach (var policy in new[] { SqlPrecompilePolicy.Auto, SqlPrecompilePolicy.Require })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(source.GetChecksum().AsSpan()),
                policy, [new("sqlite", SqliteProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default)
                .Where(s => s.Site.TerminalSymbolId.Contains(".First``1(", StringComparison.Ordinal)).ToArray();
            if (sites.Length != 3 || sites.Any(s => s.Plan != null || s.Diagnostic?.Code != "ORMPC003" ||
                (s.Diagnostic.Severity == ProtocolSeverity.Error) != (policy == SqlPrecompilePolicy.Require)))
                throw new Exception("A reused command, escaped alias or replaced slot lost its original ownership.");
        }

        // A fixed scalar without its required reference binding is a catalogue miss.
        // Do not classify it as a legal dynamic region.
        var straight = tree.WithChangedText(SourceText.From(text.Replace("slot = different;", "", StringComparison.Ordinal),
            Encoding.UTF8, SourceHashAlgorithm.Sha256));
        var without = compilation.ReplaceSyntaxTree(tree, straight);
        var removed = catalog.Bindings.Where(binding => binding.EvaluationRecipeId != "parameter.reference");
        var blocked = FluentFrontend.Analyze(without, straight, straight.FilePath,
            Convert.ToHexStringLower(straight.GetText().GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
            [new("sqlite", SqliteProfile.Create(), "fixture")], removed, catalog.Matches, default);
        if (!blocked.Any(s => s.Site.TerminalSymbolId.Contains(".First``1(", StringComparison.Ordinal) &&
            s.Diagnostic is { Code: "ORMPC002", Severity: ProtocolSeverity.Error }))
            throw new Exception("Missing explicit parameter binding was classified as dynamic.");

        var shadow = straight.WithChangedText(SourceText.From(straight.GetText() +
            "\nnamespace Korda.Orm { public static class SqlTypes { public static SqlType<int> Int32 => throw new System.Exception(); } }",
            Encoding.UTF8, SourceHashAlgorithm.Sha256));
        var lookalike = without.ReplaceSyntaxTree(straight, shadow);
        var rejected = FluentFrontend.Analyze(lookalike, shadow, shadow.FilePath,
            Convert.ToHexStringLower(shadow.GetText().GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
            [new("sqlite", SqliteProfile.Create(), "fixture")], catalog.Bindings, catalog.Matches, default);
        if (rejected.Any(s => s.Plan?.ExplicitScalar != null))
            throw new Exception("The application-owned SqlTypes.Int32 property was trusted.");
    }
}
