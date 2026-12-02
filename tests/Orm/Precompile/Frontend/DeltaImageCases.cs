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
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

internal static class DeltaImageCases
{
    private sealed record Fixture(Func<Table,Table,Query<int>> Build, string Body);
    private static Fixture Case(Func<Table,Table,Query<int>> build, [CallerArgumentExpression(nameof(build))] string source = "")
        => new(build, source[(source.IndexOf('{')+1)..source.LastIndexOf('}')]);

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        Fixture[] cases = [
            Case((t,source) => { var d=Sql.OldTable(Sql.DeleteFrom(t).AllRows()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.OldTable(Sql.DeleteFrom(t).AllRows(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.OldTable(Sql.Update(t).Set(t.Column("id",SqlTypes.Int32),Sql.Literal(9)).AllRows()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.OldTable(Sql.Update(t).Set(t.Column("id",SqlTypes.Int32),Sql.Literal(9)).AllRows(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.OldTable(Sql.MergeInto(t).Using(source).On(t.Column("id",SqlTypes.Int32).Eq(source.Column("id",SqlTypes.Int32))).WhenMatchedThenDelete()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.OldTable(Sql.MergeInto(t).Using(source).On(t.Column("id",SqlTypes.Int32).Eq(source.Column("id",SqlTypes.Int32))).WhenMatchedThenDelete(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) })); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) }),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.Update(t).Set(t.Column("id",SqlTypes.Int32),Sql.Literal(9)).AllRows()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.Update(t).Set(t.Column("id",SqlTypes.Int32),Sql.Literal(9)).AllRows(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.MergeInto(t).Using(source).On(t.Column("id",SqlTypes.Int32).Eq(source.Column("id",SqlTypes.Int32))).WhenMatchedThenDelete()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.MergeInto(t).Using(source).On(t.Column("id",SqlTypes.Int32).Eq(source.Column("id",SqlTypes.Int32))).WhenMatchedThenDelete(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.FinalTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) })); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.FinalTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) }),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.FinalTable(Sql.Update(t).Set(t.Column("id",SqlTypes.Int32),Sql.Literal(9)).AllRows()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.FinalTable(Sql.Update(t).Set(t.Column("id",SqlTypes.Int32),Sql.Literal(9)).AllRows(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.FinalTable(Sql.MergeInto(t).Using(source).On(t.Column("id",SqlTypes.Int32).Eq(source.Column("id",SqlTypes.Int32))).WhenMatchedThenDelete()); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.FinalTable(Sql.MergeInto(t).Using(source).On(t.Column("id",SqlTypes.Int32).Eq(source.Column("id",SqlTypes.Int32))).WhenMatchedThenDelete(),Sql.Select(t.Column("id",SqlTypes.Int32)).Projection); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) })).As("changed"); return Sql.Select(d.Column("id",SqlTypes.Int32)).From(d); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) })); return Sql.Select(Sql.Literal(d.Shape.Columns.Length)); }),
            Case((t,source) => { var d=Sql.OldTable(Sql.DeleteFrom(t).AllRows()); return Sql.Select(Sql.One()).Where(Sql.Literal(d.Image==DataChangeImage.Old).Eq(Sql.Literal(true))); }),
            Case((t,source) => { var d=Sql.NewTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) })); return Sql.With(new Cte[]{Sql.Cte("changed",d.Command.ReturningResult(t.Column("id",SqlTypes.Int32)))}).SelectOne(); }),
            Case((t,source) => { return Sql.Select(Sql.One()).From(Sql.NewTable(Sql.InsertInto(t,new IField[] { t.Column("id",SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) })).As("changed")); }),
            Case((t,source) => {
                var image = Sql.NewTable(Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(7) }));
                var other = image.As("another_read");
                return Sql.Select(image.Column("id", SqlTypes.Int32)).From(image).CrossJoin(other);
            }),
        ];
        const string inputs = """var root=Table.Define(Sql.Name("delta_rows")); var declared=root.WithColumns(root.Column("id",SqlTypes.Int32)); var t=declared.WithFinalRowImage(true,true); var source=Table.Define(Sql.Name("delta_input"));""";
        var methods = cases.Select((sample, index) => $"int Site{index}(OrmSession s) {{{inputs} {sample.Body.Trim().TrimEnd(';')}.First(s);}}");
        var code = "using Korda.Orm; using Korda.Orm.Execution; class Cases {" + string.Join("\n", methods) + "}";
        var text = SourceText.From(code, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("DeltaImages.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0) throw new InvalidDataException(string.Join("\n", errors.Select(d => d.ToString())));
        var catalog = MethodBindingCatalog.Core;
        var expected = catalog.Bindings.Where(binding => binding.OperationId is "data-change.image" or "data-change.command" ||
            binding.OperationId?.StartsWith("data-change.old.", StringComparison.Ordinal) == true ||
            binding.OperationId?.StartsWith("data-change.new.", StringComparison.Ordinal) == true ||
            binding.OperationId?.StartsWith("data-change.final.", StringComparison.Ordinal) == true)
            .ToDictionary(binding => binding.DocumentationId);
        var model = compilation.GetSemanticModel(tree);
        var exercised = new HashSet<string>();
        foreach (var node in tree.GetRoot().DescendantNodes().Where(node => node is InvocationExpressionSyntax or MemberAccessExpressionSyntax))
        {
            var symbol = model.GetSymbolInfo(node).Symbol;
            var method = symbol is IPropertySymbol property ? property.GetMethod : symbol as IMethodSymbol;
            var definition = (method?.ReducedFrom ?? method)?.OriginalDefinition;
            if (definition?.GetDocumentationCommentId() is { } id && expected.TryGetValue(id, out var binding) && catalog.Matches(definition, binding))
                exercised.Add(id);
        }
        if (expected.Count != 20 || !exercised.SetEquals(expected.Keys))
            throw new InvalidDataException("Missing mutating table image declarations: " + string.Join(", ", expected.Keys.Except(exercised)));
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != cases.Length) throw new InvalidDataException("A row-image terminal was lost.");
        var edits = new List<SiteReplacement>();
        foreach (var (site, sample) in sites.Zip(cases))
        {
            var root = Table.Define(Sql.Name("delta_rows"));
            var target = root.WithColumns(root.Column("id", SqlTypes.Int32)).WithFinalRowImage(true,true);
            var query = sample.Build(target,Table.Define(Sql.Name("delta_input")));
            foreach (var profile in profiles)
            {
                try
                {
                    var ordinary = SqlRenderer.Render(query,profile.Profile);
                    var actual = site.Plan?.Variants.Single().Templates[profile.Name]
                        ?? throw new InvalidDataException(sample.Body+" "+site.Diagnostic?.Code+" "+site.Diagnostic?.Message);
                    if (actual.Sql != ordinary.Sql || actual.TemplateId != ordinary.Id || !actual.Result!.Columns.SequenceEqual(ordinary.Result.Columns))
                        throw new InvalidDataException(sample.Body+" changed the "+profile.Name+" row image.");
                }
                catch (KordaOrmException e) when(e.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                {
                    if (!site.RejectedProfiles.Any(r=>r.Candidate.Name==profile.Name && r.Reason==e.Operation))
                        throw new InvalidDataException(sample.Body+" lost refusal "+e.Operation+" "+site.Diagnostic?.Message);
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, site.Plan!, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
        const string rejected = """
            using Korda.Orm; using Korda.Orm.Execution;
            class RejectedImages {
                int Opaque(OrmSession session, DataChangeDeltaTable<int> image) =>
                    Sql.Select(image.Column("id", SqlTypes.Int32)).From(image).First(session);
                int WrongProjection(OrmSession session) {
                    var target = Table.Define(Sql.Name("writes"));
                    var foreign = Table.Define(Sql.Name("other"));
                    return Sql.Select(Sql.One()).From(Sql.OldTable(Sql.DeleteFrom(target).AllRows(),
                        Sql.Select(foreign.Column("id", SqlTypes.Int32)).Projection)).First(session);
                }
            }
            """;
        var rejectedText = SourceText.From(rejected, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var rejectedTree = CSharpSyntaxTree.ParseText(rejectedText, path: Path.GetFullPath("RejectedImages.cs"));
        var failures = FluentFrontend.Analyze(basis.AddSyntaxTrees(rejectedTree), rejectedTree, rejectedTree.FilePath,
            Convert.ToHexStringLower(rejectedText.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles,
            catalog.Bindings, catalog.Matches, default);
        if (!failures.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008"]))
            throw new InvalidDataException("An opaque row image or foreign projection lost its diagnostic.");

    }
}
