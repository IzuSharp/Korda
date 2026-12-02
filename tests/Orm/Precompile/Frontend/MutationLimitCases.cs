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

internal static class MutationLimitCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string tables = """var t = Table.Define(Sql.Name("limit_rows"), [new TableKeyDefinition(["id"], true, true)]);""";
        const string update = """Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(23)).AllRows()""";
        const string delete = "Sql.DeleteFrom(t).AllRows()";
        var methods = new List<string>();
        var cases = new List<(Mutation Command, string Operation, bool Long)>();
        var table = Table.Define(Sql.Name("limit_rows"), [new TableKeyDefinition(["id"], true, true)]);
        var p32 = Sql.Param("count", SqlTypes.Int32);
        var p64 = Sql.Param("count", SqlTypes.Int64);
        foreach (bool isUpdate in new[] { true, false })
        foreach (bool wide in new[] { false, true })
        foreach (bool frozen in new[] { false, true })
        {
            var target = isUpdate ? update : delete;
            var type = wide ? "long" : "int";
            var parameter = frozen ? $"in CapturedParameter<{type}> count" : $"{type} count";
            var expression = frozen ? $"CompiledSqlReplay.Limit({target}, in count)" : $"{target}.Limit(count)";
            methods.Add($"int Site{cases.Count}(OrmSession s, {parameter}) {{ {tables} return {expression}.Execute(s); }}");
            var u = Sql.Update(table).Set(table.Column("v", SqlTypes.Int32), Sql.Literal(23)).AllRows();
            var d = Sql.DeleteFrom(table).AllRows();
            Mutation ordinary = (isUpdate, wide) switch
            {
                (true, true) => u.Limit(p64), (true, false) => u.Limit(p32),
                (false, true) => d.Limit(p64), _ => d.Limit(p32)
            };
            cases.Add((ordinary, isUpdate ? "update.limit" : "delete.limit", wide));
        }
        var source = "using Korda.Orm; using Korda.Orm.Compilation; using Korda.Orm.Execution; class Sites {" + string.Join("\n", methods) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("MutationLimits.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Count) throw new InvalidDataException("A bounded mutation terminal was lost.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, fixture) in sites.Zip(cases))
        {
            var plan = site.Plan ?? throw new InvalidDataException(site.Site.Root.Syntax + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                var actual = plan.Variants.Single().Templates[profile.Name];
                var expected = SqlRenderer.Render(fixture.Command, profile.Profile);
                if (actual.Sql != expected.Sql || actual.TemplateId != expected.Id || actual.Parameters.Length != 1 ||
                    actual.Parameters[0] with { Slot = expected.Parameters[0].Slot } != expected.Parameters[0] ||
                    actual.Parameters[0].Constraint != (fixture.Long ? ParameterValueConstraint.NonNegativeInt64 : ParameterValueConstraint.NonNegativeInt32) ||
                    plan.Captures.Length != 1)
                    throw new InvalidDataException(fixture.Operation + " changed the count constraint, carrier or query on " + profile.Name);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(site.Site.Root.Syntax + " " + reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
