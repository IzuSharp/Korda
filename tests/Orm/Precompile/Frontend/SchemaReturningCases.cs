using System.Collections.Immutable;
using System.Text;
using Korda.Orm;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Catalog;
using Korda.Orm.Compiler.Emission;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

internal static class SchemaReturningCases
{
    internal static void Verify(CSharpCompilation basis, ImmutableArray<ReferenceInput> references, ImmutableArray<SchemaInput> inputs,
        ImmutableArray<ProfileCandidate> profiles)
    {
        const string code = """
            using System.Data.Common; using System.Threading; using System.Threading.Tasks;
            using Korda.Orm; using Korda.Orm.Execution; using Example.Archive;
            class Commands {
                long Insert(DbConnection db, ProviderServices services, int limit) => Sql.InsertInto(Tables.Archive.Table).DefaultValues().ReturningResult(Tables.Archive.Id).Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
                Task<long> Delete(DbConnection db, ProviderServices services, int limit, CancellationToken t) => QueryExecutionExtensions.FirstAsync(cancellationToken: t, session:OrmSession.Borrow(db, SqliteProfile.Create(limit), services),
                    mutation: DmlOperations.ReturningResult(f1:Tables.Archive.Id, command:(Mutation)Sql.DeleteFrom(Tables.Archive.Table).Where(Sql.True())));
                long Update(DbConnection db, ProviderServices services, int limit, long value) =>
                    DmlOperations.AllRows(command: DmlOperations.Set(value: value, column: Tables.Archive.Id,
                        command: Sql.Update(Tables.Archive.Table))).ReturningResult(Tables.Archive.Id)
                        .Single(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));
                long Opaque(Mutation m, OrmSession s) => m.ReturningResult(Tables.Archive.Id).First(s);
                Mutation External() => throw new System.Exception();
                long Factory(OrmSession s) => External().ReturningResult(Tables.Archive.Id).First(s);
                long Other(Field<long> f, OrmSession s) => Sql.InsertInto(Tables.Archive.Table).DefaultValues().ReturningResult(f).First(s);
            }
            """;
        string[] terminals = ["First", "FirstOrDefault", "Single", "SingleOrDefault",
            "FirstAsync", "FirstOrDefaultAsync", "SingleAsync", "SingleOrDefaultAsync"];
        var cardinalities = terminals.Select(name => (name.EndsWith("Async", StringComparison.Ordinal) ? "Task<long>" : "long") +
            $" M{name}(DbConnection db, ProviderServices services, int limit) => Sql.InsertInto(Tables.Archive.Table).DefaultValues()" +
            $".ReturningResult(Tables.Archive.Id).{name}(OrmSession.Borrow(db, SqliteProfile.Create(limit), services));");
        var receivers = new[] {
            (Kind: "insert", Source: "Sql.InsertInto(Tables.Archive.Table).DefaultValues()"),
            (Kind: "delete", Source: "Sql.DeleteFrom(Tables.Archive.Table).Where(Sql.True())"),
            (Kind: "update", Source: "Sql.Update(Tables.Archive.Table).Set(Tables.Archive.Id, 17L).AllRows()")
        };
        var degrees = (from degree in Enumerable.Range(2, 21)
                       from receiver in receivers
                       select (Degree: degree, receiver.Kind, receiver.Source)).ToArray();
        var methods = degrees.Select(sample =>
            $"Row<{string.Join(',', Enumerable.Repeat("long", sample.Degree))}> Degree{sample.Degree}{sample.Kind}(OrmSession s) => " +
            $"{sample.Source}.ReturningResult({string.Join(',', Enumerable.Repeat("Tables.Archive.Id", sample.Degree))}).Single(s);");
        var text = SourceText.From(code + "\nclass EndpointCases {" + string.Join("\n", cardinalities.Concat(methods)) + "}", Encoding.UTF8, SourceHashAlgorithm.Sha256);
        var tree = CSharpSyntaxTree.ParseText(text, path: Path.GetFullPath("Returning.cs"));
        var compilation = basis.AddSyntaxTrees(tree);
        var catalog = MethodBindingCatalog.Core;
        var schemas = CompiledSchemaReader.Read(compilation, references, inputs, default);
        var alternatives = profiles.Select(p => p with { Opportunistic = true }).ToImmutableArray();
        var sites = Analyze(alternatives);
        if (sites.Length != 6 + terminals.Length + degrees.Length || sites.Skip(3).Take(3).Any(s => s.Diagnostic?.Code != "ORMPC003"))
            throw new Exception("A caller-owned mutation or returning field was accepted: " + string.Join(",", sites.Select(s => s.Diagnostic?.Code)));
        var declaration = Table.Define(new SqlName(["Archive"]));
        var id = declaration.Column("Id", SqlTypes.Int64);
        var table = declaration.WithColumns(id);
        ReturningMutation<long>[] expected = [Sql.InsertInto(table).DefaultValues().ReturningResult(id),
            Sql.DeleteFrom(table).Where(Sql.True()).ReturningResult(id), Sql.Update(table).Set(id, 17L).AllRows().ReturningResult(id)];
        var replacements = new List<SiteReplacement>();
        for (int i = 0; i < expected.Length; i++)
        {
            var plan = sites[i].Plan ?? throw new Exception(sites[i].Diagnostic?.Message);
            string operation = i switch { 0 => "returning.insert.fixed", 1 => "returning.delete.fixed", _ => "returning.update.fixed" };
            if (plan.SchemaReturning?.Selected is not { } selected || selected.OperationId != operation || selected.AvailabilityId != operation)
                throw new Exception("The compiler failed to select the exact mutation identity.");
            if (i == 2 && (plan.Captures is not [{ Ordinal: 0, ParameterOrdinal: 2 }] ||
                plan.EvaluationGroups is not [{ Inputs: [{ ParameterOrdinal: 2 }, { ParameterOrdinal: 1 }, { ParameterOrdinal: 0 }] }]))
                throw new Exception("The UPDATE lost its raw operand or reordered its named arguments.");
            foreach (var candidate in profiles)
            {
                if (candidate.Profile.Family == DatabaseFamily.MySql || (i == 2 && candidate.Profile.Family == DatabaseFamily.MariaDb))
                {
                    if (!sites[i].RejectedProfiles.Any(p => p.Candidate.Name == candidate.Name && p.Reason == operation + ".unsupported"))
                        throw new Exception("Missing rejected RETURNING capability " + candidate.Name);
                    continue;
                }
                var reference = SqlRenderer.Render(expected[i], candidate.Profile);
                var actual = plan.Variants.Single().Templates[candidate.Name];
                if (actual.TemplateId != reference.Id || actual.Sql != reference.Sql ||
                    !actual.Parameters.Select(p => (p.Ordinal, p.ElementIndex, p.Type)).SequenceEqual(reference.Parameters.Select(p => (p.Ordinal, p.ElementIndex, p.Type))) ||
                    !actual.Result!.Columns.SequenceEqual(reference.Result.Columns) || !actual.AppliedRuleIds.SequenceEqual(reference.AppliedRuleIds))
                    throw new Exception("The projected column, SQL or identity differs on " + candidate.Name);
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            replacements.Add(replacement);
        }
        var mysql = profiles.Single(p => p.Profile.Family == DatabaseFamily.MySql);
        var unsupported = Analyze([mysql with { Opportunistic = false }]);
        if (unsupported.Take(3).Any(site => site.Diagnostic?.Code != "ORMPC009") ||
            unsupported.Skip(6 + terminals.Length).Any(site => site.Diagnostic?.Code != "ORMPC009"))
            throw new Exception("A fixed degree or receiver bypassed required MySQL RETURNING availability.");
        var widest = catalog.Bindings.Single(b => b.GenericArity == 22 && b.DocumentationId.StartsWith("M:Korda.Orm.DmlOperations.ReturningResult``22(", StringComparison.Ordinal) &&
            b.ReceiverOperations.Any(r => r.OperationId == "returning.insert.fixed"));
        var missing = Analyze(alternatives, catalog.Bindings.Where(b => b != widest));
        if (missing.Take(3).Any(s => s.Plan is null) || missing.Skip(6 + terminals.Length).SkipLast(3).Any(s => s.Plan is null) ||
            missing.TakeLast(3).Any(s => s.Diagnostic?.Code != "ORMPC002"))
            throw new Exception("Removing only the degree-22 row affected a different receiver, degree or diagnostic.");
        foreach (var (name, item) in terminals.Zip(sites.Skip(6)))
        {
            if (item.Plan is not { } plan || !plan.Site.TerminalSymbolId.Contains("." + name + "``1(Korda.Orm.ReturningMutation", StringComparison.Ordinal) ||
                !CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out _))
                throw new Exception("The exact returning-row endpoint failed to bind and emit for " + name);
            replacements.Add(replacement);
        }
        foreach (var (sample, site) in degrees.Zip(sites.Skip(6 + terminals.Length)))
        {
            var plan = site.Plan ?? throw new Exception(site.Diagnostic?.Message);
            int degree = sample.Degree;
            Mutation target = sample.Kind switch {
                "insert" => Sql.InsertInto(table).DefaultValues(), "update" => Sql.Update(table).Set(id, 17L).AllRows(),
                "delete" => Sql.DeleteFrom(table).Where(Sql.True()), _ => throw new InvalidOperationException()
            };
            var fixedReturning = typeof(DmlOperations).GetMethods().Single(m => m.Name == "ReturningResult" && m.GetGenericArguments().Length == degree);
            var method = fixedReturning.MakeGenericMethod(Enumerable.Repeat(typeof(long), degree).ToArray());
            var ordinary = (IStatementPart)method.Invoke(null, [target, .. Enumerable.Repeat<object>(id, degree)])!;
            foreach (var candidate in profiles)
            {
                if (candidate.Profile.Family == DatabaseFamily.MySql || sample.Kind == "update" && candidate.Profile.Family == DatabaseFamily.MariaDb)
                {
                    if (!site.RejectedProfiles.Any(p => p.Candidate.Name == candidate.Name && p.Reason == $"returning.{sample.Kind}.fixed.unsupported"))
                        throw new Exception("A fixed-degree projection lost its profile-specific rejection.");
                    continue;
                }
                var render = typeof(SchemaReturningCases).GetMethod(nameof(RenderOrdinary), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                    .MakeGenericMethod(method.ReturnType.GetGenericArguments()[0]);
                var expectedPlan = ((TemplateId Id, string Sql, ResultShape Result))render.Invoke(null, [ordinary, candidate.Profile])!;
                var actual = plan.Variants.Single().Templates[candidate.Name];
                if (expectedPlan.Id != actual.TemplateId || expectedPlan.Sql != actual.Sql || expectedPlan.Result!.Columns.Length != degree ||
                    !actual.Result!.Columns.SequenceEqual(expectedPlan.Result.Columns) || !actual.Result.Members.SequenceEqual(expectedPlan.Result.Members))
                    throw new Exception($"RETURNING degree {degree} differs from runtime on {candidate.Name}.");
            }
            if (!CompiledSiteEmitter.TryEmit(compilation, plan, out var replacement, out var reason)) throw new Exception(reason);
            replacements.Add(replacement);
        }
        RewriteVerifier.Apply(compilation, replacements);

        ImmutableArray<FrontendSite> Analyze(ImmutableArray<ProfileCandidate> candidates, IEnumerable<MethodBinding>? bindings = null) =>
            FluentFrontend.Analyze(compilation, tree, tree.FilePath, Convert.ToHexStringLower(text.GetChecksum().AsSpan()), SqlPrecompilePolicy.Require,
                candidates, bindings ?? catalog.Bindings, catalog.Matches, default, schemas: schemas);
    }

    private static (TemplateId, string, ResultShape) RenderOrdinary<T>(ReturningMutation<T> mutation, SqlProfile profile)
    {
        var template = SqlRenderer.Render(mutation, profile);
        return (template.Id, template.Sql, template.Result);
    }
}
