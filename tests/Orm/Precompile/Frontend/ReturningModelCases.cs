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

internal static class ReturningModelCases
{
    private sealed record Fixture(Func<Table, Table, IStatementPart> Build, string Expression);
    private static Fixture Case(Func<Table, Table, IStatementPart> build, [CallerArgumentExpression(nameof(build))] string expression = "")
        => new(build, expression[(expression.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim());

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        Fixture[] fixtures = [
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).Returning()),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).Returning(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).Returning((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).ReturningResult(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).ReturningResult((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).ReturningResult(t.Column("v", SqlTypes.Int32)).WithReturning(Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).ReturningResult(t.Column("id", SqlTypes.Int32)).GetReturning())),
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().Returning()),
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().Returning(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().Returning((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().ReturningResult(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().ReturningResult((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().ReturningResult(t.Column("v", SqlTypes.Int32)).WithReturning(Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(21)).AllRows().ReturningResult(t.Column("id", SqlTypes.Int32)).GetReturning())),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().Returning()),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().Returning(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().Returning((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().ReturningResult(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().ReturningResult((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().ReturningResult(t.Column("v", SqlTypes.Int32)).WithReturning(Sql.DeleteFrom(t).AllRows().ReturningResult(t.Column("id", SqlTypes.Int32)).GetReturning())),
            Case((t, src) => ((Mutation)Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) })).Returning()),
            Case((t, src) => ((Mutation)Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) })).Returning(new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => ((Mutation)Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) })).Returning((System.Collections.Generic.IEnumerable<IFieldOrAsterisk>)new IFieldOrAsterisk[] { t.Column("v", SqlTypes.Int32), t.Column("id", SqlTypes.Int32) })),
            Case((t, src) => Sql.MergeInto(t).Using(src).On(t.Column("id", SqlTypes.Int32).Eq(src.Column("id", SqlTypes.Int32))).WhenMatched().ThenUpdate(Sql.Set(t.Column("v", SqlTypes.Int32), Sql.Literal(29))).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.MergeInto(t).Using(src).On(t.Column("id", SqlTypes.Int32).Eq(src.Column("id", SqlTypes.Int32))).WhenMatched().ThenUpdate(Sql.Set(t.Column("v", SqlTypes.Int32), Sql.Literal(29))).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection).WithMerge(Sql.MergeInto(t).Using(src).On(t.Column("id", SqlTypes.Int32).Eq(src.Column("id", SqlTypes.Int32))).WhenMatched().ThenUpdate(Sql.Set(t.Column("v", SqlTypes.Int32), Sql.Literal(29))).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection).GetMerge())),
            Case((t, src) => Sql.InsertInto(t).NewRecord().Set(t.Column("id", SqlTypes.Int32), Sql.Literal(17)).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(10)).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).OnConflict(new IField[] { t.Column("id", SqlTypes.Int32) }).BeginUpdate().Set(t.Column("v", SqlTypes.Int32), Sql.Literal(26)).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
        ];
        const string tables = """
            var root = Table.Define(Sql.Name("return_rows"));
            var t = root.WithColumns(root.Column("id", SqlTypes.Int32), root.Column("v", SqlTypes.Int32));
            var src = Table.Define(Sql.Name("return_source"));
            """;
        var examples = fixtures.Select((fixture, index) => $"object R{index}(OrmSession session) {{ {tables} return {fixture.Expression}.Single(session); }}");
        var source = "using Korda.Orm; using Korda.Orm.Execution; class ReturningSites {" + string.Join("\n", examples) + "}";
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("ReturningModels.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var errors = compilation.GetSemanticModel(tree).GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error);
        if (errors.Any()) throw new InvalidDataException(string.Join("\n", errors));
        var catalog = MethodBindingCatalog.Core;
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (fixtures.Length != sites.Length) throw new InvalidDataException("A RETURNING terminal was lost.");
        var root = Table.Define(Sql.Name("return_rows"));
        var target = root.WithColumns(root.Column("id", SqlTypes.Int32), root.Column("v", SqlTypes.Int32));
        var input = Table.Define(Sql.Name("return_source"));
        var edits = new List<SiteReplacement>();
        foreach (var (fixture, site) in fixtures.Zip(sites))
        {
            var part = fixture.Build(target, input);
            var plan = site.Plan ?? throw new InvalidDataException(fixture.Expression + " " + site.Diagnostic?.Code + " " + site.Diagnostic?.Message);
            foreach (var profile in profiles)
            {
                try
                {
                    var ordinary = SqlRenderer.Compile(part, profile.Profile, null);
                    var compiled = plan.Variants.Single().Templates[profile.Name];
                    if (compiled.TemplateId != ordinary.Id || compiled.Sql != ordinary.Sql || !compiled.Result!.Columns.SequenceEqual(ordinary.Result!.Columns) ||
                        !compiled.Result.Members.SequenceEqual(ordinary.Result.Members) || !compiled.Parameters.SequenceEqual(ordinary.Parameters))
                        throw new InvalidDataException(fixture.Expression + " changed the RETURNING shape on " + profile.Name);
                }
                catch (KordaOrmException error) when (error.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                {
                    if (!site.RejectedProfiles.Any(r => r.Candidate.Name == profile.Name && r.Reason == error.Operation))
                        throw new InvalidDataException(fixture.Expression + " lost " + error.Operation);
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(fixture.Expression + " " + reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }
}
