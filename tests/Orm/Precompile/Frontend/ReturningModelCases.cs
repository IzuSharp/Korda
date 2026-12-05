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

    private static void VerifyCapturedUpdate(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CapturedReturningConsumer.cs.txt"));
        var text = SourceText.From(source, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("CapturedReturning.cs"));
        var catalog = MethodBindingCatalog.Core;
        var compilation = basis.AddSyntaxTrees(tree);
        var sites = FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()),
            SqlPrecompilePolicy.Require, [.. profiles.Select(p => p with { Opportunistic = true })], catalog.Bindings, catalog.Matches, default);
        if (sites.Length != 4) throw new InvalidDataException("Lost a captured UPDATE RETURNING terminal.");
        var table = Table.Define(Sql.Name("return_order"));
        var ordinary = Sql.Update(table).Set(table.Column("first", SqlTypes.Int32), Sql.Value(17))
            .Set(table.Column("second", SqlTypes.Int32), Sql.Value(8)).AllRows().Returning(Sql.Select(Sql.Value(72)).Projection);
        var edits = new List<SiteReplacement>();
        for (int i = 0; i < sites.Length; i++)
        {
            var site = sites[i];
            var plan = site.Plan ?? throw new InvalidDataException($"UPDATE RETURNING site {i}: {site.Diagnostic?.Code} {site.Diagnostic?.Message}");
            int[] physicalOrder = i % 2 == 0 ? [0, 1, 2] : [1, 2, 0];
            if (plan.Captures.Length != 3) throw new InvalidDataException("Changed the number of RETURNING captures.");
            foreach (var profile in profiles)
            {
                try
                {
                    var rendered = SqlRenderer.Render(ordinary, profile.Profile);
                    var template = plan.Variants.Single().Templates[profile.Name];
                    var layout = plan.BindingBoundaries.Single().Layouts[new(0, profile.Name)];
                    if (rendered.Id != template.TemplateId || rendered.Sql != template.Sql ||
                        !rendered.Result.Columns.SequenceEqual(template.Result!.Columns) ||
                        !physicalOrder.SequenceEqual(layout.OccurrenceTokenMap.Select(binding => binding.SourceId)))
                        throw new InvalidDataException("Wrong UPDATE capture destinations on " + profile.Name);
                }
                catch (KordaOrmException error) when (error.Code.StartsWith("KORM-DIALECT-", StringComparison.Ordinal))
                {
                    if (!site.RejectedProfiles.Any(rejected => rejected.Candidate.Name == profile.Name && rejected.Reason == error.Operation))
                        throw new InvalidDataException($"Lost {profile.Name} refusal for {error.Operation}.");
                }
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var edit, out var reason)) throw new InvalidDataException(reason);
            edits.Add(edit);
        }
        RewriteVerifier.Apply(compilation, edits);
    }

    internal static void Verify(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCapturedUpdate(basis, profiles);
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
            Case((t, src) => Sql.Update(t).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(26)).AllRows().Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.DeleteFrom(t).AllRows().Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.InsertInto(t).DefaultValues().Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => ((Mutation)Sql.InsertInto(t).DefaultValues()).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.MergeInto(t).Using(src).On(t.Column("id", SqlTypes.Int32).Eq(src.Column("id", SqlTypes.Int32))).WhenMatched().ThenUpdate(Sql.Set(t.Column("v", SqlTypes.Int32), Sql.Literal(29))).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.MergeInto(t).Using(src).On(t.Column("id", SqlTypes.Int32).Eq(src.Column("id", SqlTypes.Int32))).WhenMatched().ThenUpdate(Sql.Set(t.Column("v", SqlTypes.Int32), Sql.Literal(29))).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection).WithMerge(Sql.MergeInto(t).Using(src).On(t.Column("id", SqlTypes.Int32).Eq(src.Column("id", SqlTypes.Int32))).WhenMatched().ThenUpdate(Sql.Set(t.Column("v", SqlTypes.Int32), Sql.Literal(29))).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection).GetMerge())),
            Case((t, src) => Sql.InsertInto(t).NewRecord().Set(t.Column("id", SqlTypes.Int32), Sql.Literal(17)).Set(t.Column("v", SqlTypes.Int32), Sql.Literal(10)).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).OnConflict(new IField[] { t.Column("id", SqlTypes.Int32) }).BeginUpdate().Set(t.Column("v", SqlTypes.Int32), Sql.Literal(26)).Returning(Sql.Select(t.Column("id", SqlTypes.Int32)).Projection)),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).Returning(Sql.Asterisk())),
            Case((t, src) => Sql.InsertInto(t, new IField[] { t.Column("id", SqlTypes.Int32), t.Column("v", SqlTypes.Int32) }).Values(new IField[] { Sql.Literal(17), Sql.Literal(10) }).ReturningResult(new IFieldOrAsterisk[] { t.Column("id", SqlTypes.Int32) })),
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
                    var ordinary = part switch
                    {
                        ReturningMutation<int> scalar => Read(scalar, profile.Profile),
                        ReturningMutation<DynamicRecord> record => Read(record, profile.Profile),
                        _ => throw new InvalidDataException("Unexpected RETURNING fixture result type.")
                    };
                    var compiled = plan.Variants.Single().Templates[profile.Name];
                    if (compiled.TemplateId != ordinary.Id || compiled.Sql != ordinary.Sql || !compiled.Result!.Columns.SequenceEqual(ordinary.Result!.Columns) ||
                        !compiled.Result.Members.SequenceEqual(ordinary.Result.Members) || !compiled.Parameters.SequenceEqual(ordinary.Parameters))
                        throw new InvalidDataException(fixture.Expression + " changed the RETURNING shape on " + profile.Name);
                    FamilyRenderParity.Check(plan, compiled, ordinary.Id, ordinary.Sql, ordinary.Result, ordinary.Parameters, ordinary.Lists);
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

        const string invalid = """
            using System.Collections.Generic; using Korda.Orm; using Korda.Orm.Execution;
            class InvalidReturning {
                DynamicRecord Unknown(OrmSession s, IEnumerable<IFieldOrAsterisk> fields) {
                    var t = Table.Define(Sql.Name("target"));
                    return Sql.DeleteFrom(t).AllRows().Returning(fields).Single(s);
                }
                DynamicRecord UnknownShape(OrmSession s) {
                    var t = Table.Define(Sql.Name("target"));
                    return Sql.DeleteFrom(t).AllRows().Returning().Single(s);
                }
                DynamicRecord Foreign(OrmSession s) {
                    var t = Table.Define(Sql.Name("target"));
                    var other = Table.Define(Sql.Name("another"));
                    return Sql.DeleteFrom(t).AllRows().Returning(other.Asterisk()).Single(s);
                }
                int UnprovenAssignment(OrmSession s, Field<int> destination, System.Func<int> get) {
                    var t = Table.Define(Sql.Name("target"));
                    return DmlOperations.Set(value: get(), command: Sql.Update(t).Set(t.Column("id", SqlTypes.Int32), get()),
                            column: destination).AllRows()
                        .Returning(Sql.Select(Sql.Value(get())).Projection).Single(s);
                }
            }
            """;
        var invalidText = SourceText.From(invalid, Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var invalidTree = CSharpSyntaxTree.ParseText(invalidText, path: Path.GetFullPath("InvalidReturning.cs"));
        var failures = FluentFrontend.Analyze(basis.AddSyntaxTrees(invalidTree), invalidTree, invalidTree.FilePath,
            Convert.ToHexStringLower(invalidText.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require, profiles, catalog.Bindings, catalog.Matches, default);
        if (!failures.Select(site => site.Diagnostic?.Code).SequenceEqual(["ORMPC004", "ORMPC008", "ORMPC008", "ORMPC004"]))
            throw new InvalidDataException("Incorrect RETURNING refusals: " + string.Join(", ", failures.Select(site => site.Diagnostic?.Code)));

        static (TemplateId Id, string Sql, ResultShape Result, ImmutableArray<ParameterOccurrence> Parameters, ImmutableArray<ListParameterShape> Lists) Read<T>(ReturningMutation<T> mutation, SqlProfile profile)
        {
            var ordinary = SqlRenderer.Render(mutation, profile);
            return (ordinary.Id, ordinary.Sql, ordinary.Result, ordinary.Parameters, ordinary.ListParameters);
        }
    }
}
