using System.Collections.Immutable;
using System.Runtime.CompilerServices;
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

internal static class WriteSourceCases
{
    private sealed record Fixture(Func<Table, Mutation> Build, string Expression);

    private static Fixture Case(Func<Table, Mutation> build, [CallerArgumentExpression(nameof(build))] string source = "")
        => new(build, source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim());

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        Fixture[] cases = [
            Case(t => Sql.Update(t).Set(t.Column("id", SqlTypes.Int32), Sql.Literal(19)).From(Sql.Name("write_source")).AllRows()),
            Case(t => Sql.Update(t).Set(t.Column("id", SqlTypes.Int32), Sql.Literal(19)).AllRows().From(Sql.Fragment(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }), "dat", Sql.Select(Sql.One().As("v")).Projection.Shape)),
            Case(t => Sql.Update(t).Set(t.Column("id", SqlTypes.Int32), Sql.Literal(19)).AllRows().From(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", "dat", Sql.Select(Sql.One().As("v")).Projection.Shape, new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) })),
            Case(t => Sql.Update(t).Set(t.Column("id", SqlTypes.Int32), Sql.Literal(19)).AllRows().From(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", "dat", Sql.Select(Sql.One().As("v")).Projection.Shape, Sql.One(), new IField[] { })),
            Case(t => Sql.DeleteFrom(t).Using(Sql.Name("write_source")).AllRows()),
            Case(t => Sql.DeleteFrom(t).AllRows().Using(Sql.Fragment(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) }), "dat", Sql.Select(Sql.One().As("v")).Projection.Shape)),
            Case(t => Sql.DeleteFrom(t).AllRows().Using(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", "dat", Sql.Select(Sql.One().As("v")).Projection.Shape, new SqlTemplatePart[] { SqlTemplatePart.From(Sql.One()) })),
            Case(t => Sql.DeleteFrom(t).AllRows().Using(PostgreSqlProfile.Create(), "(SELECT {0} AS v)", "dat", Sql.Select(Sql.One().As("v")).Projection.Shape, Sql.One(), new IField[] { })),
            Case(t => Sql.Update(t).Set(t.Column("n", SqlTypes.NullableInt32), Sql.Select(Sql.Literal(11))).AllRows()),
            Case(t => Sql.Update(t).Set<int>(t.Column("n", SqlTypes.NullableInt32), Sql.Select(Sql.Literal((int?)13)).Where(Sql.False())).AllRows()),
            Case(t => Sql.Update(t).SetReference(t.Column("s", SqlTypes.NullableText), Sql.Select(Sql.Literal("replacement"))).AllRows()),
            Case(t => Sql.MergeInto(t).UsingDual().On(Sql.True()).WhenMatchedThenDelete()),
            Case(t => Sql.MergeInto(t).UsingDual().On(Sql.True()).WhenMatchedThenDelete().With(new Cte[] { Sql.Cte("seed", Sql.Select(Sql.One().As("v"))) })),
        ];
        const string table = """var t = Table.Define(Sql.Name("write_rows"));""";
        var methods = cases.Select((fixture, index) => $"int Site{index}(OrmSession s) {{ {table} return {fixture.Expression}.Execute(s); }}");
        var code = "using Korda.Orm; using Korda.Orm.Execution; class Writes {" + string.Join("\n", methods) + "}";
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Writes.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Length) throw new InvalidDataException("A write-source terminal was lost.");
        var edits = new List<SiteReplacement>();
        foreach (var (fixture, site) in cases.Zip(sites))
        {
            var body = fixture.Build(Table.Define(Sql.Name("write_rows")));
            var plan = site.Plan ?? throw new InvalidDataException(fixture.Expression + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                try
                {
                    var ordinary = SqlRenderer.Render(body, profile.Profile);
                    var actual = plan.Variants.Single().Templates[profile.Name];
                    if (actual.TemplateId != ordinary.Id || actual.Sql != ordinary.Sql || actual.SessionRequirement != ordinary.SessionRequirement ||
                        !actual.Parameters.SequenceEqual(ordinary.Parameters) || !actual.AppliedRuleIds.SequenceEqual(ordinary.AppliedRuleIds))
                        throw new InvalidDataException(fixture.Expression + " changed on " + profile.Name);
                }
                catch (KordaOrmException error) when (error.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                {
                    if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == error.Operation))
                        throw new InvalidDataException(fixture.Expression + " lost refusal " + error.Operation);
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);

        const string rejected = """
            using Korda.Orm; using Korda.Orm.Execution;
            class RejectedWrites {
                int Unknown(OrmSession session, string raw) {
                    var t = Table.Define(Sql.Name("writes"));
                    return Sql.DeleteFrom(t).AllRows().Using(PostgreSqlProfile.Create(), raw, "src",
                        Sql.Select(Sql.One().As("v")).Projection.Shape, Sql.One()).Execute(session);
                }
                int ChangedColumn(OrmSession session) {
                    var t = Table.Define(Sql.Name("writes"));
                    var key = t.Column("id", SqlTypes.Int32);
                    key = t.Column("changed", SqlTypes.Int32);
                    return Sql.DeleteFrom(t).Where(key.Eq(Sql.One())).Using(Sql.Name("write_source")).Execute(session);
                }
                int ForeignColumn(OrmSession session) {
                    var t = Table.Define(Sql.Name("writes"));
                    var other = Table.Define(Sql.Name("read_only"));
                    return Sql.Update(t).Set(other.Column("wrong", SqlTypes.NullableInt32), Sql.Select(Sql.One())).AllRows().Execute(session);
                }
            }
            """;
        var invalidText = SourceText.From(rejected, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var invalidTree = CSharpSyntaxTree.ParseText(invalidText, path: Path.GetFullPath("RejectedWrites.cs"));
        var failures = FluentFrontend.Analyze(basis.AddSyntaxTrees(invalidTree), invalidTree, invalidTree.FilePath,
            Convert.ToHexStringLower(invalidText.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (!failures.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC004", "ORMPC008"]))
            throw new InvalidDataException("Incorrect write-source refusals: " + string.Join(", ", failures.Select(site => site.Diagnostic?.Code)));
    }
}
