using System.Collections.Immutable;
using System.Reflection;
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

internal static class BoundNoInputCommandCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "BoundNoInputCommands.cs.txt");
        const string escapes = """
            class UnprovedCommands {
                int DynamicName(System.Func<string> name, OrmSession s) =>
                    SqlRenderer.RenderAndBind(Sql.DropTable(name()).ToCommand(), SqliteProfile.Create()).Execute(s);
                int Shared(OrmSession s) {
                    var bound = SqlRenderer.RenderAndBind(Sql.DropTableIfExists("shared").ToCommand(), SqliteProfile.Create());
                    return bound.Execute(s) + bound.Execute(s);
                }
            }
            """;
        var text = SourceText.From(File.ReadAllText(path) + escapes, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: path);
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, path, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        var terminals = sites.Where(site => site.Site.TerminalSymbolId.Contains("MutationExecutionExtensions.Execute", StringComparison.Ordinal)).ToArray();
        if (terminals.Length != 7 || terminals.Skip(4).Any(site => site.Plan is not null))
            throw new InvalidDataException("A computed name or reused bound command must preserve ordinary execution.");
        var compiled = terminals.Take(4).ToArray();
        Func<SqlProfile, RenderedMutationTemplate>[] ordinary =
        [
            p => SqlRenderer.Render(Sql.DropTable("bound_drop_combined").ToCommand(), p),
            p => SqlRenderer.Render(Sql.DropTableIfExists("bound_drop_separate").WithIfExists(false).ToCommand(), p),
            p => SqlRenderer.Render(Sql.Command(SqliteProfile.Create(), "DELETE FROM bound_delete_combined WHERE id=4"), p),
            p => SqlRenderer.Render(Sql.Command(SqliteProfile.Create(), "DELETE FROM bound_delete_separate WHERE id=4"), p)
        ];
        var edits = new List<SiteReplacement>();
        foreach (var (site, render) in compiled.Zip(ordinary))
        {
            var plan = site.Plan ?? throw new InvalidDataException(site.Site.Root.Syntax + " " + site.Diagnostic);
            if (!plan.IsNonQuery || !plan.Captures.IsEmpty || !plan.ExplicitInputs.IsEmpty ||
                plan.BindingBoundaries is not [{ RequiresValidationMarker: true, OwnershipProof: OwnershipProof.SingleUseRegion } boundary] ||
                !boundary.InputStepOrdinals.SequenceEqual(boundary.InputStepOrdinals.Order()) ||
                boundary.Kind == BindingBoundaryKind.ExplicitRenderAndBind &&
                    (boundary.InputStepOrdinals is not [_, var profile, var values] || profile != boundary.ProfileInputStepOrdinal || values != boundary.ValuesInputStepOrdinal) ||
                boundary.Layouts.Values.Any(layout => !layout.OccurrenceTokenMap.IsEmpty || !layout.ListShapeInputIds.IsEmpty) ||
                plan.Variants.Single().Templates.Values.Any(template => template.RequiresZeroRowsets != (plan.ExplicitScalar!.ClosedCommand!.Body is DeclaredSqlCommand)))
                throw new InvalidDataException("An empty explicit binding must retain its own validation and declared-command result policy.");
            if (site.Site.Root.Syntax.ToString().Contains(".WithIfExists(", StringComparison.Ordinal) &&
                plan.ReceiverOperations?.Values.Contains("model.d01.droptable.WithIfExists") != true)
                throw new InvalidDataException("The closed DROP TABLE lost its selected model operation.");
            var templates = plan.Variants.Single().Templates;
            foreach (var candidate in profiles)
            {
                RenderedMutationTemplate expected;
                try { expected = render(candidate.Profile); }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && !templates.ContainsKey(candidate.Name)) { continue; }
                if (!templates.TryGetValue(candidate.Name, out var template) || template.TemplateId != expected.Id ||
                    template.Sql != expected.Sql || !template.Parameters.IsEmpty || !template.ListParameters.IsEmpty)
                    throw new InvalidDataException("The compiled command differs from its ordinary renderer on " + candidate.Name);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        var rewritten = RewriteVerifier.Apply(compilation, edits);
        using var image = new MemoryStream();
        var result = rewritten.Emit(image);
        if (!result.Success || result.Diagnostics.Any(d => d.Id == "CS9113"))
            throw new InvalidDataException(string.Join("\n", result.Diagnostics));
        var assembly = Assembly.Load(image.ToArray());
        foreach (var site in compiled)
        {
            var type = assembly.GetType("Korda.Orm.Generated.Site_" + site.Site.SiteId, throwOnError: true)!;
            var args = type.GetNestedType("Args", BindingFlags.NonPublic)!;
            var pure = type.GetMethod("Validate0", BindingFlags.Static | BindingFlags.NonPublic)!;
            var factoryType = type.GetNestedType("Factory0", BindingFlags.NonPublic)!;
            // A zero-occurrence validator has no writer or provider dependency.
            var factory = RuntimeHelpers.GetUninitializedObject(factoryType);
            var validated = args.GetMethod("FromBinding", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
            foreach (var (method, target) in new (MethodInfo, object?)[] { (pure, null), (factoryType.GetMethod("Validate")!, factory) })
            {
                try { method.Invoke(target, [Activator.CreateInstance(args)]); throw new InvalidDataException("An unvalidated binding entered the compiled factory."); }
                catch (TargetInvocationException ex) when (ex.InnerException is KordaOrmException { Code: "KORM-BIND-001", Operation: "Bind" }) { }
                method.Invoke(target, [validated]);
            }
        }
    }
}
