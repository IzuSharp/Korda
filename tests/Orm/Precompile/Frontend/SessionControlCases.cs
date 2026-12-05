using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SessionControlCases
{
    private sealed record Fixture(string Expression, Func<SqlStatement> Build);

    private static Fixture Case(Func<SqlStatement> build, [CallerArgumentExpression(nameof(build))] string source = "") =>
        new(source[(source.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim(), build);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var start = Case(() => Sql.StartTransaction());
        var rollback = Case(() => Sql.Rollback().ToSavepoint(Sql.Savepoint("target").GetName()));
        var sessionSetting = Case(() => Sql.Set(Sql.Name("sql_safe_updates"), Sql.Literal(0)).WithValue(Sql.Literal(1)));
        var localSetting = Case(() => Sql.SetLocal(Sql.Name("application_name"), Sql.Literal("new")).WithLocal(Sql.Set(Sql.Name("a"), Sql.Literal(true)).GetLocal()));
        Fixture[] cases = [
            start,
            Case(() => Sql.Commit()),
            Case(() => Sql.Rollback()),
            Case(() => Sql.Savepoint(Sql.Name("original")).WithName(Sql.ReleaseSavepoint("with space").GetName())),
            Case(() => Sql.ReleaseSavepoint(Sql.Name("original")).WithName(Sql.Savepoint("with space").GetName())),
            rollback,
            Case(() => Sql.Rollback().WithToSavepoint(Sql.Rollback().ToSavepoint("target").GetToSavepoint())),
            Case(() => Sql.Rollback().ToSavepoint("discard").WithToSavepoint(Sql.Rollback().GetToSavepoint())),
            Case(() => Sql.SetSchema(Sql.SetCatalog("public").GetCatalog()).WithSchema(Sql.SetSchema("public").GetSchema())),
            Case(() => Sql.SetCatalog(Sql.Name("discard")).WithCatalog(Sql.SetCatalog(Sql.Name("public")).GetCatalog())),
            sessionSetting,
            localSetting,
            Case(() => Sql.Set(Sql.Name("discard"), Sql.Literal("x")).WithName(Sql.SetLocal(Sql.Name("application_name"), Sql.Literal("y")).GetName())
                .WithLocal(Sql.SetLocal(Sql.Name("other"), Sql.Literal("v")).GetValue() is not null))
        ];
        var code = new StringBuilder("using Korda.Orm; using Korda.Orm.Execution; class Control {");
        for (int i = 0; i < cases.Length; i++)
            code.AppendLine($"int Run{i}(OrmSession s) => {cases[i].Expression}.Execute(s);");
        Fixture[] bound = [start, rollback, sessionSetting, localSetting];
        for (int i = 0; i < bound.Length; i++)
        {
            code.AppendLine($"int Bound{i}(int limit, OrmSession s, ParameterValues v) => SqlRenderer.RenderAndBind({bound[i].Expression}, SqliteProfile.Create(limit), v).Execute(s);");
            code.AppendLine($"int Separate{i}(int limit, OrmSession s, ParameterValues v) => SqlRenderer.Render({bound[i].Expression}, SqliteProfile.Create(limit)).Bind(v).Execute(s);");
        }
        code.Append("int Dynamic(OrmSession s, string name) => Sql.Savepoint(name).Execute(s);")
            .Append("int Wrong(OrmSession s) => Sql.Rollback().WithName(Sql.Name(\"unexpected\")).Execute(s); }");
        var text = SourceText.From(code.ToString(), Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("SessionControl.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath,
            Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
            [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        var fixtures = cases.Concat(bound.SelectMany(fixture => new[] { fixture, fixture })).ToArray();
        if (sites.Length != fixtures.Length + 2 || sites[^2].Diagnostic?.Code != "ORMPC004" || sites[^1].Diagnostic?.Code != "ORMPC008")
            throw new Exception("Session control accepted an unknown identifier or a wrong model receiver.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, fixture) in sites.Zip(fixtures))
        {
            var plan = site.Plan ?? throw new Exception(fixture.Expression + ": " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            if (site.Site.TerminalSymbolId.Contains("MutationExecutionExtensions.Execute", StringComparison.Ordinal) &&
                plan.BindingBoundaries is not [{ RequiresValidationMarker: true, OwnershipProof: OwnershipProof.SingleUseRegion }])
                throw new Exception("A closed session command lost the explicit binding guard.");
            foreach (var profile in profiles)
            {
                var templates = plan.Variants.Single().Templates;
                RenderedMutationTemplate ordinary;
                try { ordinary = SqlRenderer.Render(fixture.Build(), profile.Profile); }
                catch (KordaOrmException error) when (error.Code == "KORM-DIALECT-004")
                {
                    if (templates.ContainsKey(profile.Name)) throw new Exception("An unavailable session command was compiled for " + profile.Name);
                    continue;
                }
                if (!templates.TryGetValue(profile.Name, out var actual) || actual.TemplateId != ordinary.Id || actual.Sql != ordinary.Sql ||
                    actual.SessionRequirement != ordinary.SessionRequirement || actual.RequiresZeroRowsets != ordinary.RequiresZeroRowsets ||
                    !actual.Parameters.SequenceEqual(ordinary.Parameters) || !actual.AppliedRuleIds.SequenceEqual(ordinary.AppliedRuleIds))
                    throw new Exception("The session control command, execution guard or parameter layout diverged on " + profile.Name);
                FamilyRenderParity.Check(plan, actual, ordinary.Id, ordinary.Sql, null, ordinary.Parameters, ordinary.ListParameters);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new Exception(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
