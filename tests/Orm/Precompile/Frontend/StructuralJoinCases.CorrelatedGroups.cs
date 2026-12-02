using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static partial class StructuralJoinCases
{
    private static void VerifyCorrelatedGrouping(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        string original = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CorrelatedGroupQueries.cs.txt"));
        string invalid = original.Replace("class CorrelatedGroupQueries", "class InvalidCorrelation")
            .Replace("return Sql.Select", "var other = Table.Define(Sql.Name(\"people\"));\n        return Sql.Select")
            .Replace("seed.Column(\"id\", SqlTypes.Int32).Eq(people.", "seed.Column(\"id\", SqlTypes.Int32).Eq(other.");
        string closedInvalid = invalid.Replace("class InvalidCorrelation", "class InvalidClosedCorrelation")
            .Replace("Sql.Value(minimumCount())", "Sql.Literal(1L)").Replace("Sql.Value(enabled())", "Sql.Literal(1)");
        static string Declaration(string code) => code[code.IndexOf("internal static class", StringComparison.Ordinal)..];
        var text = SourceText.From(original + Declaration(invalid) + Declaration(closedInvalid), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("CorrelatedGroups.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 3 || sites[0].Plan is not { } plan || plan.Captures.Length != 2)
            throw new InvalidDataException("Unexpected correlated group plans: " + string.Join(", ", sites.Select(site => site.Diagnostic)));
        var people = Table.Define(Sql.Name("people"));
        var tags = Table.Define(Sql.Name("tags"));
        var seed = Table.Define(Sql.Name("seed"));
        var id = people.Column("id", SqlTypes.Int32);
        Query<int> Group(Field<int> correlatedId) => Sql.Select(id)
            .From(people).Join(tags).On(id.Eq(tags.Column("owner", SqlTypes.Int32))).GroupBy(id)
            .Having(Sql.Count().Gt(Sql.Value(1L))).AndHaving(Sql.Exists(
                Sql.Select(Sql.One()).From(seed).Where(seed.Column("id", SqlTypes.Int32).Eq(correlatedId))
                    .With(Sql.Cte("seed", Sql.Select(tags.Column("owner", SqlTypes.Int32).As("id")).From(tags)
                        .Where(tags.Column("enabled", SqlTypes.Int32).Eq(Sql.Value(1)))))));
        foreach (var profile in profiles)
        {
            var expected = SqlRenderer.Render(Group(id), profile.Profile);
            var actual = plan.Variants.Single().Templates[profile.Name];
            if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id || actual.Parameters.Length != 2 ||
                !actual.Parameters.Select(p => (p.Ordinal, p.Name, p.ElementIndex, p.Type)).SequenceEqual(
                    expected.Parameters.Select(p => (p.Ordinal, p.Name, p.ElementIndex, p.Type))) ||
                !actual.AppliedRuleIds.SequenceEqual(expected.AppliedRuleIds) || !actual.Result!.Columns.SequenceEqual(expected.Result.Columns))
                throw new InvalidDataException("The joined aggregate or its correlated occurrences differ on " + profile.Name);
            try
            {
                SqlRenderer.Render(Group(Table.Define(Sql.Name("people")).Column("id", SqlTypes.Int32)), profile.Profile);
                throw new InvalidDataException("The shared validator accepted an unrelated same-name table.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-SCOPE-001")
            {
                foreach (var refused in sites.Skip(1))
                    if (refused.Plan is not null || refused.Diagnostic is not { Code: "ORMPC008" } diagnostic ||
                        !diagnostic.Message.Contains(error.Message, StringComparison.Ordinal))
                        throw new InvalidDataException("The compiler did not report the ordinary scope failure: " + refused.Diagnostic);
            }
        }
        if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
        RewriteVerifier.Apply(compilation, [edit]);
    }
}
