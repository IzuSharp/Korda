using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class FrameEvaluationCases
{
    internal static void Verify(CSharpCompilation basis, string corpus, MethodBindingCatalog catalog)
    {
        string path = Path.Combine(corpus, "BoundFrameEvaluation.cs.txt");
        string source = File.ReadAllText(path);
        foreach (var profile in new[] { PostgreSqlProfile.Create(), SqliteProfile.Create() })
        {
            string program = profile.Family == DatabaseFamily.PostgreSql ? source :
                source.Replace("PostgreSqlProfile.Create()", "SqliteProfile.Create()", StringComparison.Ordinal);
            var text = SourceText.From(program, Encoding.UTF8, SourceHashAlgorithm.Sha256);
            var tree = CSharpSyntaxTree.ParseText(text, path: path);
            var compilation = basis.RemoveAllSyntaxTrees().AddSyntaxTrees(tree);
            var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                SqlPrecompilePolicy.Require, [new("active", profile, "test")], catalog.Bindings, catalog.Matches, default);
            var execution = sites.Where(s => s.Site.Root is Microsoft.CodeAnalysis.Operations.IInvocationOperation { TargetMethod.Name: "ToListAsync" }).ToArray();
            if (execution.Length != 6) throw new InvalidDataException("The Bind forms and both choices of the conditional frame must compile.");
            var replacements = new List<SiteReplacement>();
            foreach (var site in execution)
            {
                var method = site.Site.Root.Syntax.Ancestors().OfType<MethodDeclarationSyntax>().First().Identifier.ValueText;
                var plan = site.Plan ?? throw new InvalidDataException($"{method}/{profile.Family}: {site.Diagnostic?.Message}");
                var template = plan.Variants.Single().Templates.Single().Value;
                var offsets = template.Parameters;
                bool branch = method == "SelectFrame";
                bool removed = branch && site.Site.Root.Syntax.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                    .Any(member => member.Name.Identifier.ValueText == "WithFrameUnits");
                var constraint = method.StartsWith("Direct", StringComparison.Ordinal) || (branch && !removed)
                    ? ParameterValueConstraint.NonNegativeInt64 : ParameterValueConstraint.None;
                if (offsets.Length != (removed ? 1 : 2) || offsets[0].Constraint != constraint ||
                    offsets[^1].Constraint != ParameterValueConstraint.None || offsets[0].Slot != offsets[^1].Slot ||
                    template.Sql.Contains("ROWS BETWEEN", StringComparison.OrdinalIgnoreCase) == removed || plan.ExplicitInputs.Length != 1)
                    throw new InvalidDataException("The same logical input needs an independent constraint at each occurrence.");
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var failure))
                    throw new InvalidDataException(failure);
                replacements.Add(replacement);
            }
            RewriteVerifier.Apply(compilation, replacements);
        }
    }
}
