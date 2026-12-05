using System.Collections.Immutable;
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

internal static class ExplicitMutationCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string physicalKeys = """
            var t=Table.Define(Sql.Name("scores"),[new TableKeyDefinition(["NAME"],true,true)]);
            var name=t.Column("name",SqlTypes.Text); var key=t.Column("NAME",SqlTypes.Text); var score=t.Column("score",SqlTypes.Int64);
            var insert=Sql.InsertInto(t,name,score).Values(Sql.Literal("ALICE",SqlTypes.Text),Sql.Literal(7L,SqlTypes.Int64));
            var pending=insert.OnConflict(key).BeginUpdate();
            """;
        KeyedTargetCases.VerifyAvailableTemplates(basis,profiles,"PhysicalConflictKeys",
            [(physicalKeys,"pending.SetNonKeyToExcluded().AsInsert()"),
             (physicalKeys,"pending.SetNonPrimaryKeyToExcluded().AsInsert()"),
             (physicalKeys,"pending.SetNonConflictingKeyToExcluded().AsInsert()"),
             (physicalKeys,"pending.Set(name,Sql.Literal(\"Reserved\",SqlTypes.Text)).SetNonConflictingKeyToExcluded().AsInsert()")]);

        var t = Table.Define(Sql.Name("write_rows"), [new TableKeyDefinition(["id"], true, true)]);
        var v = t.Column("v", SqlTypes.Int32);
        var w = t.Column("w", SqlTypes.NullableInt32);
        var n = Sql.Param("n", SqlTypes.Int32);
        var wide = Sql.Param("wide", SqlTypes.Int64);
        var data = Sql.Param("data", SqlTypes.NullableInt32);
        var update = Sql.Update(t).Set(v, Sql.Literal(23)).AllRows();
        var delete = Sql.DeleteFrom(t).AllRows();
        var merge = Sql.MergeInto(t).Using(Table.Define(Sql.Name("write_source"))).On(Sql.True()).WhenMatchedThenUpdate();
        const string u = "Sql.Update(t).Set(v, Sql.Literal(23)).AllRows()";
        const string d = "Sql.DeleteFrom(t).AllRows()";
        const string m = "Sql.MergeInto(t).Using(sourceTable).On(Sql.True()).WhenMatchedThenUpdate()";
        (string Source, Mutation Command, int Count)[] cases =
        [
            (u + ".Limit(n)", update.Limit(n), 1), (u + ".Limit(wide)", update.Limit(wide), 1),
            (d + ".Limit(n)", delete.Limit(n), 1), (d + ".Limit(wide)", delete.Limit(wide), 1),
            ("Sql.Update(t).Set(v,n).Set(w,data).AllRows().Limit(n)", Sql.Update(t).Set(v,n).Set(w,data).AllRows().Limit(n), 2),
            ("Sql.Update(t).Set(Sql.Set(w,data)).AllRows()", Sql.Update(t).Set(Sql.Set(w,data)).AllRows(), 1),
            (m + ".Set(v,n).Set(w,data)", merge.Set(v,n).Set(w,data), 2),
        ];
        const string locals = """
            var t=Table.Define(Sql.Name("write_rows"), [new TableKeyDefinition(["id"],true,true)]);
            var sourceTable=Table.Define(Sql.Name("write_source"));
            var v=t.Column("v",SqlTypes.Int32); var w=t.Column("w",SqlTypes.NullableInt32);
            var n=Sql.Param("n",SqlTypes.Int32); var wide=Sql.Param("wide",SqlTypes.Int64); var data=Sql.Param("data",SqlTypes.NullableInt32);
            """;
        var methods = new List<string>();
        for (int i = 0; i < cases.Length; i++)
        {
            var sql = cases[i].Source;
            string render = i % 2 == 0 ? $"SqlRenderer.Render({sql}, PostgreSqlProfile.Create()).Bind(values)" :
                $"SqlRenderer.RenderAndBind({sql}, PostgreSqlProfile.Create(), values)";
            methods.Add($"int Site{i}(OrmSession s, ParameterValues values) {{ {locals} return {render}.Execute(s); }}");
        }
        methods.Add($"int Reassigned(OrmSession s, ParameterValues values) {{ {locals} n=Sql.Param(\"other\",SqlTypes.Int32); return SqlRenderer.Render({d}.Limit(n), PostgreSqlProfile.Create()).Bind(values).Execute(s); }}");
        methods.Add($"int Superseded(OrmSession s, ParameterValues values) {{ {locals} return SqlRenderer.Render({d}.Limit(n).Limit(wide), PostgreSqlProfile.Create()).Bind(values).Execute(s); }}");
        var source = "using Korda.Orm; using Korda.Orm.Execution; class Sites {" + string.Join("\n", methods) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ExplicitMutations.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default)
            .Where(site => site.Site.TerminalSymbolId.Contains("MutationExecutionExtensions.Execute", StringComparison.Ordinal)).ToArray();
        if (sites.Length != cases.Length + 2 || sites.Skip(cases.Length).Any(s => s.Plan is not null)) throw new InvalidDataException("Mutable and superseded handles must retain ordinary execution.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, fixture) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidDataException(site.Site.Root.Syntax + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            if (!plan.IsNonQuery || plan.ExplicitInputs.Length != fixture.Count || !plan.Captures.IsEmpty)
                throw new InvalidDataException("The mutation lost or merged explicit bindings.");
            var templates = plan.Variants.Single().Templates;
            foreach (var profile in profiles)
            {
                RenderedMutationTemplate expected;
                try { expected = SqlRenderer.Render(fixture.Command, profile.Profile); }
                catch (KordaOrmException) when (!templates.ContainsKey(profile.Name)) { continue; }
                if (!templates.TryGetValue(profile.Name, out var actual) || actual.TemplateId != expected.Id ||
                    actual.Sql != expected.Sql || actual.Parameters.Length != expected.Parameters.Length ||
                    actual.Parameters.Zip(expected.Parameters).Any(p => p.First with { Slot = p.Second.Slot } != p.Second) ||
                    plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)].OccurrenceTokenMap.Any(t => t.SourceKind != TokenSourceKind.ExplicitParameterInput))
                    throw new InvalidDataException(fixture.Source + " mismatch on " + profile.Name + ": compiled " + actual?.TemplateId + " " + actual?.Sql + " " + string.Join(",",actual?.Parameters ?? []) + "; ordinary " + expected.Id + " " + expected.Sql + " " + string.Join(",",expected.Parameters));
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        try { RewriteVerifier.Apply(compilation, edits); }
        catch (RebindException error) { throw new InvalidDataException(error.Diagnostic.ToString(), error); }
    }
}
