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
using Microsoft.CodeAnalysis.Operations;

internal static class ScopedPolicyCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using Korda.Orm;
            using Korda.Orm.Execution;
            [assembly: SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["pg"])]
            class AssemblyDefault { int Pg(OrmSession s) => Sql.Select(Sql.One()).First(s); }
            [SqlPrecompile(SqlPrecompilePolicy.Require, ProfileNames = ["lite"])]
            class WithOverride {
                int Lite(OrmSession s) => Sql.Select(Sql.One()).First(s);
                [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["pg"])]
                int MethodPg(OrmSession s) => Sql.Select(Sql.One()).First(s);
                [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = [])]
                int Empty(OrmSession s) => Sql.Select(Sql.One()).First(s);
                [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["uninstalled"])]
                int Unknown(OrmSession s) => Sql.Select(Sql.One()).First(s);
                [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["pg", "pg"])]
                int Duplicate(OrmSession s) => Sql.Select(Sql.One()).First(s);
            }
            readonly struct Input { public static implicit operator int(Input value) => throw new System.Exception("host executed conversion"); }
            class Converted { int Value(OrmSession s, Input input) => Sql.Select(Sql.Value<int>(input)).Single(s); }
            class Foreign {
                public Foreign Select() => this;
                public Foreign Where() => this;
                public int ToListAsync() => 7;
                public int Run() => Select().Where().ToListAsync();
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: "ScopedPolicy.cs");
        var compilation = basis.AddSyntaxTrees(tree);
        if (compilation.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
            throw new InvalidOperationException(error.ToString());
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, profiles, catalog.Bindings, catalog.Matches, default, []);
        var methods = sites.Select(s => s.Site.Root.Syntax.FirstAncestorOrSelf<MethodDeclarationSyntax>()!.Identifier.ValueText);
        if (!methods.SequenceEqual(["Pg", "Lite", "MethodPg", "Empty", "Unknown", "Duplicate", "Value"]))
            throw new InvalidOperationException("Unrelated methods were admitted as a Korda terminal.");
        foreach (var (site, expected) in sites.Take(3).Zip(new[] { ("pg", SqlPrecompilePolicy.Auto),
            ("lite", SqlPrecompilePolicy.Require), ("pg", SqlPrecompilePolicy.Auto) }))
        {
            if (site.Plan is not { ProfileCandidates: [var candidate], Variants: [var variant] } ||
                site.Site.Policy != expected.Item2 || candidate.Name != expected.Item1 || candidate.Opportunistic ||
                !variant.Templates.Keys.SequenceEqual([expected.Item1]))
                throw new InvalidOperationException("Policy and profile inheritance selected a different provider or mode.");
        }
        var converted = sites[^1].Plan?.Captures.Single() ?? throw new InvalidOperationException("The original user conversion was not captured.");
        if (converted.Expression is not IConversionOperation { OperatorMethod: { } selected, Parent: IArgumentOperation original } ||
            !original.InConversion.IsIdentity || !SymbolEqualityComparer.Default.Equals(selected, converted.Operation.Conversions[0].MethodSymbol))
            throw new InvalidOperationException("The selected user conversion was lost at the identity argument boundary.");
        if (sites.Skip(3).Take(3).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC006"))
            throw new InvalidOperationException("An invalid explicit profile subset received a plan.");
    }
}
