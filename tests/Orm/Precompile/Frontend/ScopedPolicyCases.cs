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
        const string mixed = """
            using Korda.Orm; using Korda.Orm.Execution;
            class Profiles {
                int Any(OrmSession s) => Sql.Select(Sql.Cardinality(Sql.ArrayType(SqlTypes.Int32), Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One()))).First(s);
                [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["pg","lite","my"])]
                int Selected(OrmSession s) => Sql.Select(Sql.Cardinality(Sql.ArrayType(SqlTypes.Int32), Sql.Array(Sql.ArrayType(SqlTypes.Int32), Sql.One()))).First(s);
            }
            """;
        var input = SourceText.From(mixed, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var mixTree = CSharpSyntaxTree.ParseText(input, path: "MixedProfileSelection.cs");
        var candidates = profiles.Where(p => p.Name is "pg" or "lite" or "my").Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var compared = FluentFrontend.Analyze(basis.AddSyntaxTrees(mixTree), mixTree, mixTree.FilePath, Convert.ToHexStringLower(input.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Auto, candidates, catalog.Bindings, catalog.Matches, default);
        var array = Sql.ArrayType(SqlTypes.Int32);
        var ordinary = Sql.Select(Sql.Cardinality(array, Sql.Array(array, Sql.One())));
        var refused = new Dictionary<string,string>(StringComparer.Ordinal);
        foreach (var p in candidates)
        {
            try { _ = SqlRenderer.Render(ordinary, p.Profile); }
            catch (KordaOrmException e) { refused.Add(p.Name, e.Operation); }
        }
        if (compared is not [{ Plan: { Variants: [var admitted] } }, { Plan: null, Diagnostic: { Code: "ORMPC009" } }] ||
            !admitted.Templates.Keys.SequenceEqual(["pg"]) || refused.Count != 2 ||
            compared.Any(site => site.RejectedProfiles.Length != refused.Count ||
                site.RejectedProfiles.Any(reason => refused.GetValueOrDefault(reason.Candidate.Name) != reason.Reason)))
            throw new InvalidOperationException("The explicit and automatic target sets lost their capability boundaries: " +
                string.Join(" | ", compared.Select(site => site.Diagnostic?.ToString() ?? "compiled")));
    }
}
