using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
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

internal static class ExplicitListCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System; using Korda.Orm; using Korda.Orm.Execution;
            class BoundMembership {
                public bool? Separate(SqlProfile p, Func<ListParam<int>,ParameterValues> obtain, OrmSession s) {
                    var list = Sql.ListParam("items", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().In(list))), p, RenderShape.Empty.WithList(list, 2)).Bind(obtain(list)).First(s);
                }
                public bool? Empty(SqlProfile p, ParameterValues supplied, OrmSession s) {
                    var list = Sql.ListParam("empty", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().NotIn(list))), p, RenderShape.Empty.WithList(list, 0)).Bind(supplied).First(s);
                }
                public bool? Combined(SqlProfile p, int a, int b, OrmSession s) {
                    var list = Sql.ListParam("items", SqlTypes.Int32);
                    return SqlRenderer.RenderAndBind(Sql.Select(Sql.Field(Sql.One().NotIn(list))), p, ParameterValues.Empty.WithList(list, new[] { a, b })).First(s);
                }
                public bool? Unknown(SqlProfile p, int count, ParameterValues supplied, OrmSession s) {
                    var list = Sql.ListParam("items", SqlTypes.Int32);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.One().In(list))), p, RenderShape.Empty.WithList(list, count)).Bind(supplied).First(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DeclaredLists.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default)
            .Where(site => site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.Execution.QueryExecutionExtensions.First`", StringComparison.Ordinal)).ToArray();
        if (sites.Length != 4 || sites[3].Plan != null || sites[3].Diagnostic?.Code != "ORMPC004")
            throw new InvalidDataException("An unproved list arity entered the explicit binding path: " + string.Join(", ", sites.Select(s => $"{s.Site.Root.Syntax.SpanStart} {s.Site.TerminalSymbolId} {s.Plan != null} [{s.Diagnostic?.Code}]")));
        var edits = new List<SiteReplacement>();
        foreach (var (site, count) in sites.Take(3).Zip(new[] { 2, 0, 2 }))
        {
            if (site.Plan is not { } plan || plan.ExplicitInputs.Length != count + 1 || plan.ExplicitInputs[0].SourceKind != ExplicitInputKind.ListShape ||
                plan.CaptureReplayPlan?.ListShapes is not [{ ExpectedCount: var shape }] || shape != count || plan.Variants is not [var variant])
                throw new InvalidDataException("Missing logical list shape or explicit sources: " + site.Diagnostic);
            var boundary = plan.BindingBoundaries.Single();
            if (boundary.RequiresValidationMarker != (count == 0) ||
                !boundary.InputStepOrdinals.SequenceEqual(boundary.InputStepOrdinals.Order()) ||
                boundary.Kind == BindingBoundaryKind.ExplicitRenderAndBind && boundary.InputStepOrdinals is not [_, _, _])
                throw new InvalidDataException("Explicit list arguments must precede binding in C# order and preserve empty binding validation.");
            foreach (var template in variant.Templates.Values)
                if (template.ListParameters is not [{ Count: var size }] || size != count ||
                    !template.Parameters.Select(p => p.ElementIndex).SequenceEqual(Enumerable.Range(0, count)))
                    throw new InvalidDataException("The explicit list's shape or physical order changed.");
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
            edits.Add(edit);
        }
        var rewritten = RewriteVerifier.Apply(compilation, edits);
        VerifyEmptyBinding(rewritten, sites[1].Site.SiteId, profiles.Length);
        VerifyNestedLists(basis, profiles);
        VerifyRecords(basis, profiles);
    }

    private static void VerifyEmptyBinding(CSharpCompilation compilation, string siteId, int profileCount)
    {
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        if (!emitted.Success) throw new InvalidDataException(string.Join("\n", emitted.Diagnostics));
        image.Position = 0;
        var context = new AssemblyLoadContext(nameof(VerifyEmptyBinding), isCollectible: true);
        try
        {
            var site = context.LoadFromStream(image).GetType("Korda.Orm.Generated.Site_" + siteId, throwOnError: true)!;
            var args = site.GetNestedType("Args", BindingFlags.NonPublic)!;
            var source = site.GetNestedType("Source", BindingFlags.NonPublic)!;
            var handles = site.GetNestedType("Handles", BindingFlags.NonPublic)!;
            object Source(ListParam<int> handle) => Activator.CreateInstance(source, Activator.CreateInstance(handles, handle), null)!;
            var list = Sql.ListParam("test", SqlTypes.Int32);
            var wrong = Sql.ListParam("wrong", SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Id = new SqlTypeId("other") }));
            var values = ParameterValues.Empty.WithList(list, Array.Empty<int>());
            const BindingFlags methods = BindingFlags.NonPublic | BindingFlags.Static;
            for (int i = 0; i < profileCount; i++)
            {
                var read = site.GetMethod("Read" + i, methods)!;
                var validate = site.GetMethod("Validate" + i, methods)!;
                var from = Source(list);
                var validated = read.Invoke(null, [from, values]);
                validate.Invoke(null, [validated]);
                ExpectBind(() => validate.Invoke(null, [Activator.CreateInstance(args)]), "KORM-BIND-001");
                ExpectBind(() => read.Invoke(null, [from, ParameterValues.Empty]), "KORM-BIND-001");
                ExpectBind(() => read.Invoke(null, [from, ParameterValues.Empty.WithList(list, new[] { 1 })]), "KORM-BIND-003");
                var other = Source(wrong)!;
                ExpectBind(() => read.Invoke(null, [other, ParameterValues.Empty.WithList(wrong, Array.Empty<int>())]), "KORM-BIND-002");
            }
        }
        finally { context.Unload(); }

        static void ExpectBind(Action action, string code)
        {
            try { action(); }
            catch (TargetInvocationException error) when (error.InnerException is KordaOrmException { Operation: "Bind" } bind && bind.Code == code) { return; }
            throw new InvalidDataException("The generated empty list binding did not report " + code);
        }
    }

    private static void VerifyNestedLists(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            #nullable enable
            using Korda.Orm; using Korda.Orm.Execution;
            class NestedMembership {
                public bool? Nested(SqlProfile p, ParameterValues v, OrmSession s) {
                    var table = Table.Define(Sql.Name("membership_records"));
                    var id = table.Column("n", SqlTypes.Int32);
                    var a = Sql.ListParam("id", SqlTypes.Int32);
                    var b = Sql.ListParam("bools", SqlTypes.NullableBoolean);
                    return SqlRenderer.Render(Sql.Select(Sql.Field(Sql.Field(id.In(a)).In(b))).From(table), p,
                        RenderShape.Empty.WithList(b, 0).WithList(a, 2)).Bind(v).First(s);
                }
                public bool? Physical(SqlProfile p, int value, OrmSession s) {
                    var table = Table.Define(Sql.Name("membership_records"));
                    var id = table.Column("n", SqlTypes.Int32);
                    var a = Sql.ListParam("id", SqlTypes.Int32);
                    var b = Sql.ListParam("bools", SqlTypes.NullableBoolean);
                    return SqlRenderer.RenderAndBind(Sql.Select(Sql.Field(Sql.Field(id.In(a)).In(b))).From(table), p,
                        ParameterValues.Empty.WithList(b, new bool?[] { true }).WithList(a, new[] { value, 2 })).First(s);
                }
                public int Inline(int value, OrmSession s) => Sql.Select(Sql.Literal(value)).First(s);
                public bool? Expanded(System.Collections.Generic.IEnumerable<int> values, OrmSession s) =>
                    Sql.Select(Sql.Field(Sql.One().In(values))).First(s);
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("NestedMembership.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default)
            .Where(site => site.Site.TerminalSymbolId.StartsWith("M:Korda.Orm.Execution.QueryExecutionExtensions.First`", StringComparison.Ordinal)).ToArray();
        if (sites.Length != 4 || sites.Skip(2).Any(site => site.Plan is not null || site.Diagnostic is null))
            throw new InvalidDataException("A runtime literal or unknown expanded list entered a fixed template.");
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < 2; i++)
        {
            if (sites[i].Plan is not { Variants: [var variant] } plan || plan.CaptureReplayPlan?.ListShapes is not
                [{ LogicalSlot: 0, ExpectedCount: 2 }, { LogicalSlot: 1, ExpectedCount: var outerCount }] || outerCount != i)
                throw new InvalidDataException("Nested logical membership order changed: " + sites[i].Diagnostic);
            foreach (var template in variant.Templates.Values)
            {
                if (template.ListParameters is not [{ Count: 2 } first, var second] || second.Count != i ||
                    first.ElementType != SqlTypes.Int32.Descriptor || second.ElementType != SqlTypes.NullableBoolean.Descriptor ||
                    !template.Parameters.Select(p => (p.Slot, p.ElementIndex)).SequenceEqual(i == 0 ? [] :
                        new[] { (first.Slot, 0), (first.Slot, 1), (second.Slot, 0) }))
                    throw new InvalidDataException("A logical list was erased, reordered, or emitted as the wrong physical slot.");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
            edits.Add(edit);
        }
        var rewritten = RewriteVerifier.Apply(compilation, edits);
        var nullable = rewritten.GetDiagnostics().Where(d => d.Id == "CS8604").ToArray();
        if (nullable.Length != 0) throw new InvalidDataException(string.Join("\n", nullable.AsEnumerable()));
    }

    private static void VerifyRecords(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        const string source = """
            using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution;
            class RecordMembership {
                public bool? Physical(OrmSession s) {
                    var table = Table.Define(Sql.Name("membership_records"));
                    var n = table.Column("n", SqlTypes.Int32);
                    var row = Sql.SelectDynamic(n).From(table).First(s);
                    return Sql.Select(Sql.Field(Sql.One().In((IEnumerable<DynamicRecord>)[row]))).First(s);
                }
                public bool? Direct(OrmSession s) {
                    var row = Sql.SelectDynamic(Sql.One()).First(s);
                    return Sql.Select(Sql.Field(Sql.Two().NotIn(new[] { row, row }))).First(s);
                }
                public bool? Empty(OrmSession s) => Sql.Select(Sql.Field(Sql.One().In(new DynamicRecord[0]))).First(s);
                public bool? Unproved(OrmSession s, DynamicRecord row) =>
                    Sql.Select(Sql.Field(Sql.One().NotIn((IEnumerable<DynamicRecord>)[row]))).First(s);
                public bool? WrongType(OrmSession s) {
                    var row = Sql.SelectDynamic(Sql.Literal("text")).First(s);
                    return Sql.Select(Sql.Field(Sql.One().In(new[] { row }))).First(s);
                }
            }
            """;
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("RecordMembership.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.AsEnumerable()));
        var catalog = MethodBindingCatalog.Core;
        foreach (var policy in new[] { SqlPrecompilePolicy.Require, SqlPrecompilePolicy.Auto })
        {
            var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
                policy, profiles, catalog.Bindings, catalog.Matches, default)
                .Where(s => s.Site.Root.Syntax.ToString().StartsWith("Sql.Select(Sql.Field(", StringComparison.Ordinal)).ToArray();
            if (sites.Length != 5 || sites.Skip(3).Any(s => s.Plan is not null || s.Diagnostic?.Code != "ORMPC004"))
                throw new InvalidDataException("An opaque or mismatched materialized record was accepted.");
            var edits = new List<SiteReplacement>();
            foreach (var (site, count) in sites.Take(3).Zip(new[] { 1, 2, 0 }))
            {
                if (site.Plan is not { Variants: [var variant] } plan || plan.Captures.Length != count ||
                    variant.Templates.Count != profiles.Length || variant.Templates.Values.Any(t => t.Parameters.Length != count ||
                    !t.ListParameters.IsEmpty || t.Parameters.Any(p => p.Type != SqlTypes.Int32.Descriptor)))
                    throw new InvalidDataException("The materialized record lost its physical cell layout: " + site.Diagnostic);
                if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var diagnostic)) throw new InvalidDataException(diagnostic);
                edits.Add(edit);
            }
            RewriteVerifier.Apply(compilation, edits);
        }
    }
}
